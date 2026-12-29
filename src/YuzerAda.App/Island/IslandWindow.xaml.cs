using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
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

    private static readonly TimeSpan Slow = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan PinTime = TimeSpan.FromSeconds(6);
    private const double CompactHeight = 28;
    private const double AlertBarWidth = 90;
    private static readonly Size WideSize = new(422, 228);
    private static readonly Size WindowSize = new(620, 410);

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
        InitializeMotion();
        _tabButtons = [.. TabBar.Children.Cast<Button>()];
        _tabs = [new HomeTab(ctx), new NotificationsTab(ctx), new ShelfTab(ctx), new ClipboardTab(ctx), new AppsTab(ctx), _widgetsTab = new WidgetsTab(ctx.Widgets, IsPointerOverPill),
            _toolsTab = new ToolsTab(ctx, ctx.Servers, ctx.Http)];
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
        StopFlight();
        PlaceWindow();
    }

    private void PlaceWindow()
    {
        _monitor = _monitors.Resolve(_ctx.Settings.MonitorId);
        if (_monitor is not { } m) return;
        var window = WindowBox(m);
        var (x, y) = (m.WorkArea.X + window.X * Unit(m), m.WorkArea.Y + window.Y * Unit(m));
        // Farklı ölçekli ekrana geçişte WPF pencereyi yeniden boyutlandırıp kaydırır; ikinci çağrı yeri düzeltir.
        NativeMethods.MoveWindow(WindowHandle, x, y);
        NativeMethods.MoveWindow(WindowHandle, x, y);
        PlacePill(null);
    }

    /// <summary>Adanın kendi biriminin kaç fiziksel piksel olduğu: ekranın ölçeği ile adanın büyüklüğü.</summary>
    private double Unit(MonitorInfo m) => m.Scale * _ctx.Settings.Look.IslandScale;

    /// <summary>Çalışma alanı, sol üstü sıfır olacak biçimde ve ada biriminde.</summary>
    private Box Area(MonitorInfo m) => new(0, 0, m.WorkArea.Width / Unit(m), m.WorkArea.Height / Unit(m));

    private Box WindowBox(MonitorInfo m) =>
        IslandPlacement.Window(Place(m).X, Place(m).Y, WindowSize.Width, WindowSize.Height, Area(m));

    private Box PillBox(MonitorInfo m, Size size) =>
        IslandPlacement.Pill(Place(m).X, Place(m).Y, size.Width, size.Height, Area(m));

    /// <summary>Üst kenardaki ada yukarı kayarak, başka yerdeki solarak gizlenir.</summary>
    /// <param name="pace">Hareketin hızı; null ise hemen yerine geçer.</param>
    private void PlacePill(Pace? pace)
    {
        if (_monitor is not { } m) return;
        // Taşınırken boyu da değişiyorsa kenara o anki boyuyla dayanır; son boyuna göre yer değiştirip sıçramaz.
        var size = pace is null && (_inFlight || _isMoving) ? new Size(Pill.Width, Pill.Height) : _size;
        var (window, pill) = (WindowBox(m), PillBox(m, size));
        var atTop = pill.Y <= IslandPlacement.Gap;
        var x = pill.CenterX - window.X - WindowSize.Width / 2;
        var y = _isTucked && atTop ? HiddenOffset : pill.Y - window.Y - IslandPlacement.Gap;
        if (pace is { } p)
        {
            Go(_slideX, x, p);
            Go(_slideY, y, p);
        }
        else
        {
            _slideX.Snap(x);
            _slideY.Snap(y);
            ApplyMotion();
        }
        HandleSlide.X = x;
        HandleSlide.Y = atTop ? 0 : pill.Y - window.Y + CompactHeight / 2 - 4;
        Pill.BeginAnimation(OpacityProperty, Animate(_isTucked && !atTop ? 0 : 1, Appear));
        Handle.BeginAnimation(OpacityProperty, Animate(_isTucked ? 0.9 : 0, Appear));
    }

    public void ShowAlert(IslandAlert alert)
    {
        // Geniş görünümde ses zaten görünür; kapanınca eski uyarı çıkmasın.
        if (_isWide) return;
        _state.ShowAlert(alert);
        Refresh();
    }

    public void ShowMessage(IslandMessage message)
    {
        _state.ShowMessage(message);
        Refresh();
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
        MoveGlow(animate: false);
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
        _byKeyboard = true;
        SetWide(!_isWide);
        _byKeyboard = false;
        Refresh();
    }

    /// <summary>Adayı verilen sekmede açar ve bir süre açık tutar (kısayol tuşu, komut paleti).</summary>
    /// <returns>Tam ekran bir pencere yüzünden ada görünmüyorsa false.</returns>
    public bool Open(int tab)
    {
        if (!IsVisible || tab < 0 || tab >= _tabs.Length) return false;
        Pin();
        _byKeyboard = true;
        SetWide(true);
        SelectTab(tab);
        UpdateShape();
        _byKeyboard = false;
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
        UpdateShape();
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
            FinishMotion();
            Hide();
        }
        else if (!fullscreen && !IsVisible)
        {
            Show();
        }
    }

    private void UpdateTuck()
    {
        var active = _isWide || _isMoving || _inFlight || Pill.IsMouseOver || IsDraggedOver || IsCursorAtEdge() ||
            _state.Mode is IslandMode.Alert or IslandMode.Message;
        if (active) _lastActive = Environment.TickCount64;
        var tuck = AutoHide.ShouldHide(_ctx.Settings.Island.AutoHide, _cover == WindowCover.Maximized, active,
            TimeSpan.FromMilliseconds(Environment.TickCount64 - _lastActive));
        if (tuck == _isTucked) return;
        _isTucked = tuck;
        PlacePill(Tucking);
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
        if (unread > _unreadSeen) PulseOnce(_badgePulse);
        _unreadSeen = unread;
        BadgeText.Text = unread > 99 ? "99+" : unread.ToString();
        var meeting = _ctx.Calendar.Badge;
        MeetingBadge.Visibility = When(Look.ShowMeeting && meeting.Length > 0 && mode != IslandMode.Alert);
        MeetingText.Text = meeting;
        System.Windows.Automation.AutomationProperties.SetName(MeetingText, $"Randevuya kalan: {meeting}");
        var (servers, services) = (_ctx.Servers.Board.DownCount, _ctx.Windows.Services.DownCount);
        var down = servers + services;
        DownBadge.Visibility = When(Look.ShowDown && down > 0 && mode != IslandMode.Alert);
        if (down > _downSeen) PulseOnce(_downPulse);
        _downSeen = down;
        DownText.Text = down.ToString();
        System.Windows.Automation.AutomationProperties.SetName(DownText, services == 0 ? $"Yanıt vermeyen sunucu: {servers}" : $"Yanıt vermeyen sunucu: {servers}, durmuş hizmet: {services}");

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

    private void RenderWide(DateTime now)
    {
        WideClock.Text = now.ToString("HH:mm", Format.Turkish);
        WideDate.Text = now.ToString("d MMM ddd", Format.Turkish);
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
        {
            // Seçili sekmenin zemini, düğmelerin altında kayan işarettir.
            if (i == index) _tabButtons[i].Background = Brushes.Transparent;
            else _tabButtons[i].SetResourceReference(BackgroundProperty, "IslandFill");
        }
        MoveGlow(animate: _isWide && !_byKeyboard);
    }

    private void SetWide(bool wide)
    {
        if (_isWide == wide) return;
        _isWide = wide;
        // Yeni bildirim varken açılınca doğrudan bildirimler görünsün; yoksa ilk sekmeyle başla.
        // "Süre doldu" yalnızca Ana sekmede yazar.
        if (wide)
        {
            SelectTab(_ctx.Notifications.UnreadCount > 0 && IsShown(NotificationsIndex) ? NotificationsIndex : _state.IsTimerFinished ? 0 : FirstTab);
            MoveGlow(animate: false); // İşaret, açılan adada baştan yerinde dursun.
        }
        else StopTyping();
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
        _byKeyboard = true;
        SetWide(false);
        _byKeyboard = false;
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
        if (_isWide) Wide.Height = _tabs[_tab] is ISizedTab sized ? sized.IslandHeight : WideSize.Height;
        ShowView(_isWide ? Wide : message ? MessageView : Compact);
        if (current is not null && current != _shownMessage) RenderMessage(current);
        var size = _isWide ? new Size(WideSize.Width, Wide.Height)
            : message ? new Size(_messageWidth, MessageHeight)
            : MeasureCompact();
        if (size == _size) return;
        var pace = _byKeyboard ? ByKeyboard
            : size.Height == _size.Height || (_isWide && _size.Width == size.Width) ? Resizing
            : size.Height < _size.Height ? Shrinking
            : message ? Arriving : Opening;
        _size = size;
        Go(_width, size.Width, pace);
        Go(_height, size.Height, pace);
        PlacePill(pace);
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

        MessageView.Width = double.NaN;
        MessageView.Measure(new Size(double.PositiveInfinity, MessageHeight));
        _messageWidth = Math.Clamp(Math.Ceiling(MessageView.DesiredSize.Width) + 38, 320, 580);
        MessageView.Width = _messageWidth - 36;
        PulseOnce(_iconPulse);
    }

    private static Visibility When(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private static string Glyph(string icon) => icon switch
    {
        "volume" => "\uE767",
        "mute" => "\uE74F",
        "charging" => "\uE945",
        "battery" => "\uE83F",
        "lowbattery" => "\uE851",
        "timer" => "\uE916",
        "drop" => "\uE896",
        "capslock" => "\uE765",
        _ => "\uE946",
    };

    private void OnPillSizeChanged(object sender, SizeChangedEventArgs e) => RoundCorners(e.NewSize.Height);

    private void RoundCorners(double height) => Pill.CornerRadius = new CornerRadius(Math.Min(Look.Corners, height / 2));

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (_inFlight) _enteredInFlight = true; // Yanından geçen ada açılmaz; konunca hâlâ üstündeyse açılır.
        else if (!_isMoving) OpenByPointer();
    }

    private void OpenByPointer()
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
        _caught = _inFlight && !_isWide;
        Catch();
        if (_isMessage) Go(_lift, 0.97, Pressing); // Basıldığı an belli olsun.
        var at = e.GetPosition(Pill);
        _pressedAt = !_isWide || at.Y <= HeaderHeight ? at : null;
    }

    /// <summary>Buraya yalnızca boş yere basış gelir; düğmeler ve satırlar kendileri işler.</summary>
    private void OnPress(object sender, MouseButtonEventArgs e) => _pressedAt = e.GetPosition(Pill);

    private void OnPressMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) _pressedAt = null;
        if (!_isMoving)
        {
            if (_pressedAt is not { } start || (e.GetPosition(Pill) - start).Length < MoveThreshold) return;
            _isMoving = true;
            Mouse.Capture(Pill); // Basılı düğme bırakılır, tıklanmış sayılmaz.
            SetWide(false);
            Refresh();
            Grab();
        }
        e.Handled = true;
        if (NativeMethods.GetCursorPos(out var at)) _trail.Add(at.X, at.Y, e.Timestamp);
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
            (p.X - target.WorkArea.X) / Unit(target) + _grabX.Value, (p.Y - target.WorkArea.Y) / Unit(target) - _size.Height / 2 + _grabY.Value, Area(target));
        Reposition();
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = null;
        Go(_lift, 1, Pressing);
        if (!_isMoving)
        {
            if (!_caught) return;
            _caught = false;
            e.Handled = true; // Havada tutmak, mesaja tıklamak sayılmasın.
            if (!_isMessage) OpenByPointer();
            return;
        }
        e.Handled = true; // Taşımak, mesaja tıklamak sayılmasın.
        (_released, _releasedAt) = (true, e.Timestamp);
        Pill.ReleaseMouseCapture();
    }

    /// <summary>Basılı tutup dışarı çekmek vazgeçmektir.</summary>
    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isMoving) Go(_lift, 1, Pressing);
    }

    private void OnCaptureLost(object sender, MouseEventArgs e)
    {
        if (!_isMoving || Mouse.Captured == Pill) return;
        _isMoving = false;
        _pressedAt = null;
        Go(_lift, 1, Flying);
        Throw();
        if (!_inFlight) PlacePill(Resizing);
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
        var from = TabBar.Children.IndexOf(_tabButtons[_tab]);
        SelectTab(Array.IndexOf(_tabButtons, (Button)sender));
        SlideTab(Math.Sign(TabBar.Children.IndexOf(_tabButtons[_tab]) - from));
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
        var opened = !_isWide;
        SetWide(true);
        if (!stays) SelectTab(target);
        if (opened) MoveGlow(animate: false);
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
