using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using YuzerAda.App.Interop;
using YuzerAda.App.Services;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Display;
using YuzerAda.Core.Island;
using YuzerAda.Core.Layout;
using YuzerAda.Core.Mail;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>
/// Pencere sabit boyuttadır; içindeki hap büyüyüp küçülür. Saydam pikseller tıklamayı alttaki pencereye geçirir.
/// </summary>
public partial class IslandWindow : Window
{
    private const int NotificationsIndex = 1;
    private const int ShelfIndex = 2;
    private const int AppsIndex = 4;
    private const int WidgetsIndex = 5;
    private const int ToolsIndex = 6;
    private const double MessageHeight = 40;
    private const double HiddenOffset = -48;
    private const double HeaderHeight = 48;
    private const double MoveThreshold = 8;
    private const double BubbleGap = 6;

    private static readonly TimeSpan Slow = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan PinTime = TimeSpan.FromSeconds(6);
    private const double CompactHeight = 28;
    private const double AlertBarWidth = 90;
    private static readonly Size WideSize = new(422, 228);
    private static readonly Size WindowSize = new(620, 432);

    private readonly IslandContext _ctx;
    private readonly IslandState _state;
    private readonly CountdownTimer _timer;
    private readonly MonitorService _monitors;
    private readonly FullscreenService _fullscreen = new();
    private readonly DispatcherTimer _tick;
    private readonly UserControl[] _tabs;
    private readonly Button[] _tabButtons;
    private readonly ToolsTab _toolsTab;
    private readonly WidgetsTab _widgetsTab;
    private bool _toolWasRunning;
    private Point? _pressedAt;
    private bool _isMoving;
    private NativeMethods.POINT? _swappedAt; // Kabarcığa tıklandığında farenin yeri.
    private bool _isTyping;
    private nint _previousWindow;
    private MonitorInfo? _monitor;
    private WindowCover _cover;
    private Size _size;
    private int _tab;
    private bool _isWide;
    private bool _isMessage;
    private IslandMessage? _shownMessage;
    private double _messageWidth;
    private bool _isTucked;
    private bool _menuOwnsTyping; // Pencere yalnızca üst şeridin menüsü için etkin yapıldı.
    private bool _timerSeen;
    private long _lastShellCheck;
    private long _lastActive = Environment.TickCount64;
    private long _pinnedUntil;
    private long _lastDragOver = -10_000;

    public IslandWindow(IslandContext ctx, MonitorService monitors)
    {
        (_ctx, _state, _timer, _monitors) = (ctx, ctx.State, ctx.Timer, monitors);
        InitializeComponent();
        _tabButtons = [.. TabBar.Children.Cast<Button>()];
        _tabs = [new HomeTab(ctx), new NotificationsTab(ctx), new ShelfTab(ctx), new ClipboardTab(ctx), new AppsTab(ctx), _widgetsTab = new WidgetsTab(ctx.Widgets, IsPointerOverPill),
            _toolsTab = new ToolsTab(ctx, ctx.Servers, ctx.Http), new ControlTab(ctx)];
        foreach (var tab in _tabs)
        {
            if (tab is ITypingTab typing)
            {
                typing.TypingRequested += () =>
                {
                    _menuOwnsTyping = false;
                    StartTyping();
                };
                typing.TypingEnded += StopTyping;
            }
            if (tab is ISizedTab sized) sized.IslandHeightChanged += UpdateShape;
        }
        ctx.Widgets.IsOverIsland = OnWidgetDragged;
        PreviewKeyDown += OnKey;
        ApplyLook();
        SelectTab(FirstTab);

        _tick = new DispatcherTimer { Interval = Slow };
        _tick.Tick += (_, _) => Refresh();
        _monitors.Changed += Reposition;
        ctx.Notifications.EntriesChanged += Refresh;
        ctx.Servers.Changed += Refresh;
        ctx.Windows.Changed += Refresh;
        ctx.Calendar.Changed += Refresh;
        Loaded += (_, _) =>
        {
            Refresh();
            _tick.Start();
        };
        Closed += (_, _) =>
        {
            _tick.Stop();
            _monitors.Changed -= Reposition;
            ctx.Notifications.EntriesChanged -= Refresh;
            ctx.Servers.Changed -= Refresh;
            ctx.Windows.Changed -= Refresh;
            ctx.Calendar.Changed -= Refresh;
        };
    }

    private nint WindowHandle => new WindowInteropHelper(this).Handle;

    private bool IsPinned => Environment.TickCount64 < _pinnedUntil;

    private void Pin() => _pinnedUntil = Environment.TickCount64 + (long)PinTime.TotalMilliseconds;

    /// <summary>Ping veya yol izleme sürerken ada kapanmaz; kapanırsa araç yarıda kesilir.</summary>
    private bool IsToolRunning => _tab == ToolsIndex && _toolsTab.IsBusy;

    private bool IsDraggedOver => Environment.TickCount64 - _lastDragOver < 500;

    /// <summary>Alt+F4 adayı yok etmesin; uygulama kapanırken WPF bu iptali dinlemez.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = true;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.AddExStyle(WindowHandle, NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
        Reposition();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(Reposition);
    }

    /// <summary>Seçili ekranda, kullanıcının bıraktığı yere koyar (başlangıçta üst orta).</summary>
    public void Reposition()
    {
        _monitor = _monitors.Resolve(_ctx.Settings.MonitorId);
        if (_monitor is not { } m) return;
        var window = WindowBox(m);
        var (x, y) = (m.WorkArea.X + window.X * Unit(m), m.WorkArea.Y + window.Y * Unit(m));
        // Farklı ölçekli ekrana geçişte WPF pencereyi yeniden boyutlandırıp kaydırır; ikinci çağrı yeri düzeltir.
        NativeMethods.MoveWindow(WindowHandle, x, y);
        NativeMethods.MoveWindow(WindowHandle, x, y);
        PlacePill(animate: false);
    }

    /// <summary>Adanın kendi biriminin kaç fiziksel piksel olduğu: ekranın ölçeği ile adanın büyüklüğü.</summary>
    private double Unit(MonitorInfo m) => m.Scale * _ctx.Settings.Look.IslandScale;

    /// <summary>Çalışma alanı, sol üstü sıfır olacak biçimde ve ada biriminde.</summary>
    private Box Area(MonitorInfo m) => new(0, 0, m.WorkArea.Width / Unit(m), m.WorkArea.Height / Unit(m));

    private Box WindowBox(MonitorInfo m) =>
        IslandPlacement.Window(_ctx.Settings.Island.X, _ctx.Settings.Island.Y, WindowSize.Width, WindowSize.Height, Area(m));

    private Box PillBox(MonitorInfo m, Size size) =>
        IslandPlacement.Pill(_ctx.Settings.Island.X, _ctx.Settings.Island.Y, size.Width, size.Height, Area(m));

    /// <summary>Üst kenardaki ada yukarı kayarak, başka yerdeki solarak gizlenir.</summary>
    private void PlacePill(bool animate)
    {
        if (_monitor is not { } m) return;
        var (window, pill) = (WindowBox(m), PillBox(m, _size));
        var atTop = pill.Y <= IslandPlacement.Gap;
        var x = pill.CenterX - window.X - WindowSize.Width / 2;
        var y = _isTucked && atTop ? HiddenOffset : pill.Y - window.Y - IslandPlacement.Gap;
        Move(Slide, TranslateTransform.XProperty, x);
        Move(Slide, TranslateTransform.YProperty, y);
        HandleSlide.X = x;
        HandleSlide.Y = atTop ? 0 : pill.Y - window.Y + CompactHeight / 2 - 4;
        Pill.BeginAnimation(OpacityProperty, Animate(_isTucked && !atTop ? 0 : 1));
        Handle.BeginAnimation(OpacityProperty, Animate(_isTucked ? 0.9 : 0));

        void Move(TranslateTransform target, DependencyProperty property, double to)
        {
            target.BeginAnimation(property, animate ? Animate(to) : null);
            if (!animate) target.SetValue(property, to);
        }
    }

    public void ShowAlert(IslandAlert alert)
    {
        // Geniş görünümde ses zaten görünür; kapanınca eski uyarı çıkmasın.
        if (_isWide) return;
        _state.ShowAlert(alert);
        Refresh();
        if (alert.IsWarning) Shine();
    }

    public void ShowMessage(IslandMessage message)
    {
        _state.ShowMessage(message);
        Refresh();
        if (message.Glow) Shine();
    }

    private void Shine()
    {
        if (IsVisible && Look.Rainbow) Glow.Play();
    }

    public void RemoveSticky(string app)
    {
        _state.RemoveSticky(app);
        Refresh();
    }

    /// <summary>Tepsi menüsünden değişen ayar, açık sekmelere de yansısın.</summary>
    public void OnSettingsChanged()
    {
        foreach (var tab in _tabs.OfType<ListTab>()) tab.Invalidate();
        Refresh();
    }

    private LookSettings Look => _ctx.Settings.Look;

    private bool IsShown(int tab) => Look.Tabs.Exists(t => (int)t.Tab == tab && t.Visible);

    private int FirstTab => (int)(Look.Tabs.Find(t => t.Visible)?.Tab ?? IslandTab.Home);

    /// <summary>Adanın üst şeridindeki sağ tık menüsünden istendi.</summary>
    public event Action? LookRequested;

    private void OnEditLook(object sender, RoutedEventArgs e) => LookRequested?.Invoke();

    /// <summary>Menü adanın dışına taşar; fare menüye geçince ada kapanmasın, dışarı tıklanınca menü kapansın.</summary>
    private void OnStripMenuOpening(object sender, ContextMenuEventArgs e)
    {
        _menuOwnsTyping |= !(_isTyping && IsActive);
        StartTyping();
    }

    // Seçilen iş önce yapılır; açtığı pencerenin odağı geri alınmasın. Menüden önce yazı yazılıyorduysa yazma sürer.
    private void OnStripMenuClosed(object sender, RoutedEventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        if (_menuOwnsTyping) StopTyping();
    }, DispatcherPriority.Background);

    /// <summary>Büyüklük, köşeler ve sekmeler. Renkler ve yazı tipi kaynaklardan kendiliğinden değişir.</summary>
    public void ApplyLook()
    {
        var scale = Look.IslandScale;
        (Width, Height) = (WindowSize.Width * scale, WindowSize.Height * scale);
        Root.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);
        TabBar.Children.Clear();
        foreach (var tab in Look.Tabs.Where(t => t.Visible)) TabBar.Children.Add(_tabButtons[(int)tab.Tab]);
        RoundCorners(Pill.ActualHeight > 0 ? Pill.ActualHeight : CompactHeight);
        _shownMessage = null; // Yazı tipi değiştiyse mesajın genişliği de değişir.
        if (WindowHandle != 0) Reposition();
    }

    /// <summary>Görünüm düzenlenirken değişiklik görülsün diye adayı bir süre açık tutar.</summary>
    public void Preview()
    {
        if (!IsVisible) return;
        Pin();
        if (!_isWide) SetWide(true);
        else if (!IsShown(_tab)) SelectTab(FirstTab);
        Refresh();
    }

    /// <summary>Ekran görüntüsü alınırken ada görünmez olur; yeri ve durumu değişmez.</summary>
    public void SetHidden(bool hidden) => Opacity = hidden ? 0 : 1;

    public nint NativeHandle => WindowHandle;

    /// <summary>Kısayol tuşu: açıksa kapatır, kapalıysa bir süre açık tutar.</summary>
    public void Toggle()
    {
        if (!IsVisible) return;
        _pinnedUntil = _isWide ? 0 : Environment.TickCount64 + (long)PinTime.TotalMilliseconds;
        SetWide(!_isWide);
        Refresh();
    }

    /// <summary>Adayı verilen sekmede açar ve bir süre açık tutar (kısayol tuşu, komut paleti).</summary>
    /// <returns>Tam ekran bir pencere yüzünden ada görünmüyorsa false.</returns>
    public bool Open(int tab)
    {
        if (!IsVisible || tab < 0 || tab >= _tabs.Length) return false;
        Pin();
        SetWide(true);
        SelectTab(tab);
        UpdateShape();
        Refresh();
        return true;
    }

    public void OpenWidget(WidgetKind kind)
    {
        _widgetsTab.Show(kind);
        Open(WidgetsIndex);
    }

    public void OpenTools(ToolsSection section)
    {
        _toolsTab.Show(section);
        Open(ToolsIndex);
    }

    /// <summary>Komut paletine yazılan "ping sunucu" gibi komutları Araçlar sekmesinde çalıştırır.</summary>
    public void RunNet(NetTool tool, string target)
    {
        // Görünmeyen ada sonucu gösteremez; araç arkada boşuna çalışmasın.
        if (Open(ToolsIndex)) _toolsTab.RunNet(tool, target);
    }

    public void Refresh()
    {
        if (_timer.TryConsumeFinished())
        {
            if (_ctx.Settings.Island.TimerMelody) MelodyPlayer.Play();
            else SystemSounds.Exclamation.Play();
            // Pomodoro döngüsündeyse sıradaki evre kendiliğinden başlar; değilse "Süre doldu" kalır.
            Shine();
            var pomodoro = _ctx.Pomodoro;
            if (!pomodoro.Advance()) _state.ShowTimerFinished();
            else if (!_isWide) _state.ShowAlert(new IslandAlert("timer", Pomodoro.Announce(pomodoro.Phase, pomodoro.Round, _timer.Remaining), null));
        }

        CheckWindowsBelow();
        // Klavyeyle başlatılan araç bitince ada hemen kapanmasın, sonuç okunabilsin.
        if (_toolWasRunning && !IsToolRunning) Pin();
        _toolWasRunning = IsToolRunning;
        if (_isWide && !Pill.IsMouseOver && !IsPinned && !IsDraggedOver && !(_isTyping && IsActive) && !IsToolRunning)
        {
            SetWide(false);
            if (_timerSeen) _state.DismissTimerFinished();
            _timerSeen = false;
        }
        // Okunurken veya geniş görünüm açıkken mesajın süresi işlemesin.
        if (_isWide || (_isMessage && Pill.IsMouseOver)) _state.KeepMessage();
        _state.MediaAllowed = Look.ShowMedia;
        UpdateShape();
        RenderBubble();
        UpdateTuck();

        if (_isWide) RenderWide(DateTime.Now);

        var changing = _state.Mode switch
        {
            IslandMode.Timer => !_timer.IsPaused,
            IslandMode.Alert => !_state.IsTimerFinished,
            IslandMode.Message => true,
            _ => false,
        };
        // Gizlenebilen ada, farenin üst kenara gelişini hızlı fark etmeli.
        var interval = _isWide || changing || _ctx.Settings.Island.AutoHide != AutoHideMode.Never ? Fast : Slow;
        if (_tick.Interval != interval) _tick.Interval = interval;
    }

    /// <summary>Ada, tam ekran bir pencere yüzünden gizli; mesajlar görünmez.</summary>
    public bool IsHiddenByFullscreen => _cover == WindowCover.Fullscreen;

    /// <summary>Pencereleri taramak görece pahalıdır; saniyede bir yeter.</summary>
    private void CheckWindowsBelow()
    {
        if (Environment.TickCount64 - _lastShellCheck < 900) return;
        _lastShellCheck = Environment.TickCount64;
        _cover = _monitor is { } m ? _fullscreen.Inspect(m) : WindowCover.None;
        var fullscreen = _cover == WindowCover.Fullscreen;
        if (fullscreen) _state.ClearMessages();
        if (fullscreen && IsVisible)
        {
            _pinnedUntil = 0;
            SetWide(false);
            Hide();
        }
        else if (!fullscreen && !IsVisible)
        {
            Show();
        }
    }

    private void UpdateTuck()
    {
        var active = _isWide || _isMoving || Pill.IsMouseOver || Bubble.IsMouseOver || IsDraggedOver || IsCursorAtEdge() ||
            _state.Mode is IslandMode.Alert or IslandMode.Message;
        if (active) _lastActive = Environment.TickCount64;
        var tuck = AutoHide.ShouldHide(_ctx.Settings.Island.AutoHide, _cover == WindowCover.Maximized, active,
            TimeSpan.FromMilliseconds(Environment.TickCount64 - _lastActive));
        if (tuck == _isTucked) return;
        _isTucked = tuck;
        PlacePill(animate: true);
    }

    /// <summary>Fare, adanın üstündeki ekran kenarında mı? Saydam bölge fare olayı üretmediği için konum okunur.</summary>
    private bool IsCursorAtEdge()
    {
        if (_ctx.Settings.Island.AutoHide == AutoHideMode.Never || _monitor is not { } m) return false;
        if (!NativeMethods.GetCursorPos(out var p)) return false;
        var pill = PillBox(m, _size);
        if (pill.Y > IslandPlacement.Gap) return IsPointerNear(0); // Solan ada da fare olayı üretmez.
        return Math.Abs(p.X - m.WorkArea.X - pill.CenterX * Unit(m)) <= 130 * Unit(m) &&
            p.Y >= m.WorkArea.Y && p.Y <= m.WorkArea.Y + 8 * Unit(m);
    }

    private void RenderCompact(DateTime now)
    {
        var mode = _state.Mode;
        ClockText.Visibility = When(mode != IslandMode.Alert);
        ClockText.Text = now.ToString(_ctx.Settings.Island.ShowDate ? "d MMM ddd  HH:mm" : "HH:mm", Format.Turkish);
        MediaView.Visibility = When(mode == IslandMode.Media && Look.ShowMedia);
        TimerView.Visibility = When(mode == IslandMode.Timer);
        AlertView.Visibility = When(mode == IslandMode.Alert);
        var unread = _ctx.Notifications.UnreadCount;
        Badge.Visibility = When(Look.ShowUnread && unread > 0 && mode != IslandMode.Alert);
        BadgeText.Text = unread > 99 ? "99+" : unread.ToString();
        var meeting = _ctx.Calendar.Badge;
        MeetingBadge.Visibility = When(Look.ShowMeeting && meeting.Length > 0 && mode != IslandMode.Alert);
        MeetingText.Text = meeting;
        System.Windows.Automation.AutomationProperties.SetName(MeetingText, $"Randevuya kalan: {meeting}");
        var (servers, services) = (_ctx.Servers.Board.DownCount, _ctx.Windows.Services.DownCount);
        var down = servers + services;
        DownBadge.Visibility = When(Look.ShowDown && down > 0 && mode != IslandMode.Alert);
        DownText.Text = down.ToString();
        System.Windows.Automation.AutomationProperties.SetName(DownText, services == 0 ? $"Yanıt vermeyen sunucu: {servers}" : $"Yanıt vermeyen sunucu: {servers}, durmuş hizmet: {services}");

        var microphone = _ctx.Microphone;
        CameraDot.Visibility = When(_ctx.Privacy.Camera.Count > 0 && mode != IslandMode.Alert);
        MicrophoneDot.Visibility = When(_ctx.Privacy.Microphone.Count > 0 && !microphone.IsMuted && mode != IslandMode.Alert);
        MicrophoneOff.Visibility = When(microphone.IsAvailable && microphone.IsMuted && mode != IslandMode.Alert);

        switch (mode)
        {
            case IslandMode.Media:
                MediaTitle.Text = _state.Media?.Title;
                break;
            case IslandMode.Timer:
                TimerIcon.Visibility = When(_timer.IsPaused);
                TimerText.Text = Format.Countdown(_timer.Remaining);
                TimerText.Foreground = (Brush)FindResource(_ctx.Pomodoro.Phase == PomodoroPhase.Break ? "IslandBreak" : "IslandTimer");
                break;
            case IslandMode.Alert when _state.CurrentAlert is { } alert:
                AlertIcon.Text = Glyph(alert.Icon);
                AlertText.Text = alert.Text;
                AlertBar.Visibility = When(alert.Level is not null);
                AlertFill.Width = AlertBarWidth * Math.Clamp(alert.Level ?? 0, 0, 1);
                break;
        }
    }

    private void RenderBubble()
    {
        var companion = _isWide || _isMessage || _isMoving ? null : _state.Companion;
        BubbleHost.Visibility = When(companion is not null);
        if (companion is null) return;
        var art = companion == IslandMode.Media ? _ctx.Media.Art : null;
        if ((BubbleArt.Fill as ImageBrush)?.ImageSource != art) BubbleArt.Fill = art is null ? null : new ImageBrush(art) { Stretch = Stretch.UniformToFill };
        BubbleIcon.Visibility = When(companion == IslandMode.Media && art is null);
        BubbleText.Visibility = When(companion == IslandMode.Timer);
        BubbleText.Text = Format.Bubble(_timer.Remaining);
        BubbleText.SetResourceReference(TextBlock.ForegroundProperty, _ctx.Pomodoro.Phase == PomodoroPhase.Break ? "IslandBreak" : "IslandTimer");
        Bubble.ToolTip = companion == IslandMode.Media ? $"{_state.Media?.Title}\nTıkla: adaya al" : "Geri sayım\nTıkla: adaya al";
        PlaceBubble();
    }

    /// <summary>Adanın sağında durur; sağda yer yoksa soluna geçer. Ada genişlerken onunla kayar.</summary>
    private void PlaceBubble()
    {
        var side = _monitor is { } m && PillBox(m, _size) is var pill && pill.Right + BubbleGap + CompactHeight > Area(m).Width ? -1 : 1;
        BubbleSlide.X = side * (Pill.ActualWidth / 2 + BubbleGap + CompactHeight / 2);
    }

    private void OnBubblePress(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void OnBubble(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        // Ada büyüyünce duran farenin altına girer; kullanıcı adaya gelmiş sayılmasın.
        _swappedAt = NativeMethods.GetCursorPos(out var at) ? at : null;
        _state.Swap();
        Refresh();
    }

    private void RenderWide(DateTime now)
    {
        WideClock.Text = now.ToString("HH:mm", Format.Turkish);
        WideDate.Text = now.ToString(TabBar.Children.Count > 7 ? "d MMM" : "d MMM ddd", Format.Turkish); // Sekmeler sığsın.
        ((IIslandTab)_tabs[_tab]).Refresh();
        // "Süre doldu" yalnızca Ana sekmede yazar; başka sekmedeyken okunmuş sayılmaz.
        _timerSeen |= _tab == 0 && _state.IsTimerFinished;
    }

    private void SelectTab(int index)
    {
        if (_tab != index) StopTyping(); // Yazı kutusu önceki sekmede kaldı.
        _tab = index;
        TabHost.Content = _tabs[index];
        (_tabs[index] as ListTab)?.OnShown();
        for (var i = 0; i < _tabButtons.Length; i++)
            _tabButtons[i].SetResourceReference(BackgroundProperty, i == index ? "IslandSelected" : "IslandFill");
    }

    private void SetWide(bool wide)
    {
        if (_isWide == wide) return;
        _isWide = wide;
        // Yeni bildirim varken açılınca doğrudan bildirimler görünsün; yoksa ilk sekmeyle başla.
        // "Süre doldu" yalnızca Ana sekmede yazar.
        if (wide) SelectTab(_ctx.Notifications.UnreadCount > 0 && IsShown(NotificationsIndex) ? NotificationsIndex : _state.IsTimerFinished ? 0 : FirstTab);
        else
        {
            StopTyping();
            TabHost.Content = null; // Görünmeyen widget arka planda çalışmasın.
        }
        UpdateShape();
    }

    /// <summary>Ada normalde klavyeyi almaz; yazı yazılırken alır ve başka yere tıklanana veya Esc'e kadar açık kalır.</summary>
    private void StartTyping()
    {
        if (_isTyping && IsActive) return;
        _isTyping = true;
        if (!IsActive) _previousWindow = NativeMethods.GetForegroundWindow();
        NativeMethods.RemoveExStyle(WindowHandle, NativeMethods.WS_EX_NOACTIVATE);
        Activate();
    }

    private void StopTyping()
    {
        _menuOwnsTyping = false;
        // Düğmeye tıklamak da pencereyi etkin yapabilir; yalnızca yazı yazıldıysa geri alınacak bir şey vardır.
        if (!_isTyping) return;
        _isTyping = false;
        // Odak uygulamanın başka bir penceresindeyse (komut ekleme penceresi) ona dokunma.
        if (IsKeyboardFocusWithin) Keyboard.ClearFocus();
        NativeMethods.AddExStyle(WindowHandle, NativeMethods.WS_EX_NOACTIVATE);
        // Yazılan pencereye geri dön; kullanıcı başka yere tıkladıysa ada zaten etkin değildir.
        if (IsActive && _previousWindow != 0) NativeMethods.SetForegroundWindow(_previousWindow);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !_isWide) return;
        e.Handled = true;
        SetWide(false);
        Refresh();
    }

    private bool IsPointerOverPill() => IsPointerNear(0);

    private bool IsPointerNear(double margin)
    {
        if (_monitor is not { } m || !NativeMethods.GetCursorPos(out var p)) return false;
        var pill = PillBox(m, _size);
        var (x, y) = ((p.X - m.WorkArea.X) / Unit(m), (p.Y - m.WorkArea.Y) / Unit(m));
        return x >= pill.X - margin && x <= pill.Right + margin && y >= pill.Y - IslandPlacement.Gap - margin && y <= pill.Bottom + margin;
    }

    /// <summary>Masaüstündeki widget sürüklenirken çağrılır; adanın üstündeyse bırakılabileceğini söyler.</summary>
    private bool OnWidgetDragged()
    {
        if (!IsVisible || _isWide || !IsShown(WidgetsIndex) || !IsPointerNear(12)) return false;
        ShowAlert(new IslandAlert("drop", "Adaya bırak", null));
        return true;
    }

    private void UpdateShape()
    {
        var current = !_isWide && _state.Mode == IslandMode.Message ? _state.CurrentMessage : null;
        var message = _isMessage = current is not null;
        if (current is not null && current != _shownMessage) RenderMessage(current);
        Wide.Visibility = When(_isWide);
        Wide.Height = _isWide && _tabs[_tab] is ISizedTab sized ? sized.IslandHeight : WideSize.Height;
        MessageView.Visibility = When(message);
        Compact.Visibility = When(!_isWide && !message);
        var size = _isWide ? new Size(WideSize.Width, Wide.Height)
            : message ? new Size(_messageWidth, MessageHeight)
            : MeasureCompact();
        if (size == _size) return;
        _size = size;
        Pill.BeginAnimation(WidthProperty, Animate(size.Width));
        Pill.BeginAnimation(HeightProperty, Animate(size.Height));
        PlacePill(animate: true);
    }

    private Size MeasureCompact()
    {
        RenderCompact(DateTime.Now);
        Compact.Measure(new Size(double.PositiveInfinity, CompactHeight));
        return new Size(Math.Ceiling(Compact.DesiredSize.Width) + 2, CompactHeight);
    }

    /// <summary>Ada, tek satırın sığacağı kadar genişler.</summary>
    private void RenderMessage(IslandMessage message)
    {
        _shownMessage = message;
        MessageIcon.Text = message.App == "Süre takibi" ? "\uE72E" : message.App == "Kısayol" ? "\uE765" : message.Sticky ? "\uE916" : MailRules.IsMail(message.App) ? "\uE715" : message.App == "Takvim" ? "\uE787" : "\uE8BD";
        MessageApp.Text = message.App;
        MessageTitle.Text = message.Title;
        MessageText.Text = message.Text;
        MessageText.Visibility = When(message.Text.Length > 0);
        MessageTitle.MaxWidth = message.Text.Length > 0 ? 190 : 400; // Uzun gönderen adı konuya yer bıraksın.

        MessageView.Visibility = Visibility.Visible; // Gizli öğe ölçülemez.
        MessageView.Width = double.NaN;
        MessageView.Measure(new Size(double.PositiveInfinity, MessageHeight));
        _messageWidth = Math.Clamp(Math.Ceiling(MessageView.DesiredSize.Width) + 38, 320, 580);
        MessageView.Width = _messageWidth - 36;
    }

    private static DoubleAnimation Animate(double to) =>
        new(to, TimeSpan.FromMilliseconds(250)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };

    private static Visibility When(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private static string Glyph(string icon) => icon switch
    {
        "volume" => "\uE767",
        "mute" => "\uE74F",
        "mic" => "\uE720",
        "micoff" => "\uF781",
        "charging" => "\uE945",
        "battery" => "\uE83F",
        "lowbattery" => "\uE851",
        "timer" => "\uE916",
        "drop" => "\uE896",
        "capslock" => "\uE765",
        _ => "\uE946",
    };

    private void OnPillSizeChanged(object sender, SizeChangedEventArgs e) 
    {
        RoundCorners(e.NewSize.Height);
        if (BubbleHost.Visibility == Visibility.Visible) PlaceBubble();
    }

    private void RoundCorners(double height)
    {
        var radius = Math.Min(Look.Corners, height / 2);
        Pill.CornerRadius = new CornerRadius(radius);
        Glow.SetCorners(radius);
    }

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (_isMoving || IsStillAfterSwap()) return;
        Enter();
    }

    /// <summary>WPF, yerleşim değişince fare kıpırdamasa da olay üretir; gerçek konuma bakılır.</summary>
    private bool IsStillAfterSwap()
    {
        if (_swappedAt is not { } from) return false;
        if (NativeMethods.GetCursorPos(out var p) && Math.Abs(p.X - from.X) <= 3 && Math.Abs(p.Y - from.Y) <= 3) return true;
        _swappedAt = null;
        return false;
    }

    private void Enter()
    {
        _pinnedUntil = 0;
        MelodyPlayer.Stop(); // Kullanıcı adaya geldi; uyarı görevini yaptı.
        if (!_isMessage) SetWide(true);
        Refresh();
    }

    /// <summary>
    /// Ada üzerine gelince açıldığı için, tutulan yer çoğu zaman bir sekme düğmesidir; üst şeritte düğmeden de sürüklenebilir.
    /// </summary>
    private void OnPreviewPress(object sender, MouseButtonEventArgs e)
    {
        var at = e.GetPosition(Pill);
        _pressedAt = !_isWide || at.Y <= HeaderHeight ? at : null;
    }

    /// <summary>Buraya yalnızca boş yere basış gelir; düğmeler ve satırlar kendileri işler.</summary>
    private void OnPress(object sender, MouseButtonEventArgs e) => _pressedAt = e.GetPosition(Pill);

    private void OnPressMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) _pressedAt = null;
        if (_swappedAt is not null && !IsStillAfterSwap()) Enter();
        if (!_isMoving)
        {
            if (_pressedAt is not { } start || (e.GetPosition(Pill) - start).Length < MoveThreshold) return;
            _isMoving = true;
            Mouse.Capture(Pill); // Basılı düğme bırakılır, tıklanmış sayılmaz.
            SetWide(false);
            Refresh();
        }
        e.Handled = true;
        FollowPointer();
    }

    private void FollowPointer()
    {
        if (!NativeMethods.GetCursorPos(out var p)) return;
        var target = _monitors.All().FirstOrDefault(m =>
            p.X >= m.Bounds.X && p.X < m.Bounds.Right && p.Y >= m.Bounds.Y && p.Y < m.Bounds.Bottom);
        if (target is null) return;
        if (target.Id != _monitor?.Id) _ctx.Settings.MonitorId = target.Id;
        var island = _ctx.Settings.Island;
        (island.X, island.Y) = IslandPlacement.FromDrop(
            (p.X - target.WorkArea.X) / Unit(target), (p.Y - target.WorkArea.Y) / Unit(target) - _size.Height / 2, Area(target));
        Reposition();
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = null;
        if (!_isMoving) return;
        e.Handled = true; // Taşımak, mesaja tıklamak sayılmasın.
        Pill.ReleaseMouseCapture();
    }

    private void OnCaptureLost(object sender, MouseEventArgs e)
    {
        if (!_isMoving || Mouse.Captured == Pill) return;
        _isMoving = false;
        _pressedAt = null;
        _ctx.Save();
        Refresh();
    }

    private void OnPillClick(object sender, MouseButtonEventArgs e)
    {
        if (!_isMessage || _state.CurrentMessage is not { } message) return;
        _state.DismissMessage();
        message.Dismissed?.Invoke();
        AppLauncher.OpenApp(message.AppId);
        Refresh();
    }

    private void OnTab(object sender, RoutedEventArgs e)
    {
        SelectTab(Array.IndexOf(_tabButtons, (Button)sender));
        Refresh();
    }

    /// <summary>Dosya sürüklerken sekme düğmesinin üstüne gelince o sekmeye geçer.</summary>
    private void OnTabDragEnter(object sender, DragEventArgs e) => SelectTab(Array.IndexOf(_tabButtons, (Button)sender));

    private void OnDragOver(object sender, DragEventArgs e)
    {
        // Adayı bu sürükleme açtıysa dosya rafa gider; açık adada kullanıcının geçtiği sekme kalır.
        var stays = _isWide && _tab is (ShelfIndex or AppsIndex);
        var target = IsShown(ShelfIndex) ? ShelfIndex : IsShown(AppsIndex) ? AppsIndex : -1;
        var files = e.Data.GetDataPresent(DataFormats.FileDrop) && (stays || target >= 0);
        e.Effects = files ? DragDropEffects.Copy & e.AllowedEffects : DragDropEffects.None;
        if (files && e.Effects == DragDropEffects.None) e.Effects = DragDropEffects.Link & e.AllowedEffects;
        e.Handled = true;
        if (!files) return;
        _lastDragOver = Environment.TickCount64;
        SetWide(true);
        if (!stays) SelectTab(target);
        Refresh();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
        if (_tab == AppsIndex) ((AppsTab)_tabs[AppsIndex]).Add(paths);
        else ((ShelfTab)_tabs[ShelfIndex]).Add(paths);
        _pinnedUntil = Environment.TickCount64 + 2000; // Bırakılanın eklendiği görülsün.
        Refresh();
    }
}
