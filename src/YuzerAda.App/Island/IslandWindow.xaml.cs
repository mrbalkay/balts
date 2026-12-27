using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using YuzerAda.App.Interop;
using YuzerAda.App.Services;
using YuzerAda.Core.Display;
using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>
/// Pencere sabit boyuttadır; içindeki hap büyüyüp küçülür. Saydam pikseller tıklamayı alttaki pencereye geçirir.
/// </summary>
public partial class IslandWindow : Window
{
    private static readonly TimeSpan Slow = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(200);
    private static readonly Size CompactSize = new(180, 36);
    private static readonly Size MessageSize = new(380, 62);
    private static readonly Size WideSize = new(380, 150);

    private readonly AppSettings _settings;
    private readonly IslandState _state;
    private readonly CountdownTimer _timer;
    private readonly MediaService _media;
    private readonly MonitorService _monitors;
    private readonly FullscreenService _fullscreen = new();
    private readonly DispatcherTimer _tick;
    private MonitorInfo? _monitor;
    private bool _isWide;
    private Size _size = CompactSize;

    public IslandWindow(AppSettings settings, IslandState state, CountdownTimer timer, MediaService media, MonitorService monitors)
    {
        (_settings, _state, _timer, _media, _monitors) = (settings, state, timer, media, monitors);
        InitializeComponent();
        _tick = new DispatcherTimer { Interval = Slow };
        _tick.Tick += (_, _) => Refresh();
        _monitors.Changed += Reposition;
        Loaded += (_, _) =>
        {
            Refresh();
            _tick.Start();
        };
        Closed += (_, _) =>
        {
            _tick.Stop();
            _monitors.Changed -= Reposition;
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.AddExStyle(Handle, NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
        Reposition();
    }

    private nint Handle => new WindowInteropHelper(this).Handle;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(Reposition);
    }

    /// <summary>Seçili monitörün üst ortasına taşır.</summary>
    public void Reposition()
    {
        _monitor = _monitors.Resolve(_settings.MonitorId);
        if (_monitor is not { } m) return;
        var x = m.Bounds.CenterX - Width * m.Scale / 2;
        // Farklı ölçekli ekrana geçişte WPF pencereyi yeniden boyutlandırıp kaydırır; ikinci çağrı yeri düzeltir.
        NativeMethods.MoveWindow(Handle, x, m.WorkArea.Y);
        NativeMethods.MoveWindow(Handle, x, m.WorkArea.Y);
    }

    public void ShowAlert(IslandAlert alert)
    {
        _state.ShowAlert(alert);
        Refresh();
    }

    public void ShowMessage(IslandMessage message)
    {
        _state.ShowMessage(message);
        Refresh();
    }

    public void Refresh()
    {
        if (_timer.TryConsumeFinished())
        {
            _state.ShowTimerFinished();
            SystemSounds.Exclamation.Play();
        }

        UpdateVisibility();
        if (_isWide && !Pill.IsMouseOver)
        {
            SetWide(false);
            _state.DismissTimerFinished(); // Geniş görünümde okundu.
        }

        // Okunurken veya geniş görünüm açıkken mesajın süresi işlemesin.
        if (_isWide || (_size == MessageSize && Pill.IsMouseOver)) _state.KeepMessage();
        UpdateShape();

        var now = DateTime.Now;
        if (_isWide) RenderWide(now);
        else RenderCompact(now);

        var changing = _state.Mode switch
        {
            IslandMode.Timer => !_timer.IsPaused,
            IslandMode.Alert or IslandMode.Message => true,
            _ => false,
        };
        // Bekleyen "Süre doldu" durağandır; saatlerce hızlı yenileme gerektirmez.
        var interval = _isWide || (changing && !(_state.IsTimerFinished && _state.Mode == IslandMode.Alert)) ? Fast : Slow;
        if (_tick.Interval != interval) _tick.Interval = interval;
    }

    private void UpdateVisibility()
    {
        var busy = _monitor is { } m && _fullscreen.IsBusy(m);
        if (busy) _state.ClearMessages();
        if (busy && IsVisible)
        {
            SetWide(false);
            Hide();
        }
        else if (!busy && !IsVisible)
        {
            Show();
        }
    }

    private void RenderCompact(DateTime now)
    {
        var mode = _state.Mode;
        ClockView.Visibility = When(mode == IslandMode.Clock);
        MediaView.Visibility = When(mode == IslandMode.Media);
        TimerView.Visibility = When(mode == IslandMode.Timer);
        AlertView.Visibility = When(mode == IslandMode.Alert);

        switch (mode)
        {
            case IslandMode.Clock:
                ClockView.Text = now.ToString("HH:mm", Format.Turkish);
                break;
            case IslandMode.Media:
                MediaTitle.Text = _state.Media?.Title;
                break;
            case IslandMode.Timer:
                TimerIcon.Text = _timer.IsPaused ? "\uE769" : "\uE916";
                TimerText.Text = Format.Countdown(_timer.Remaining);
                break;
            case IslandMode.Message when _state.CurrentMessage is { } message:
                MessageIcon.Text = IsMail(message.App) ? "\uE715" : "\uE8BD";
                MessageApp.Text = message.App;
                MessageTitle.Text = message.Title;
                MessageText.Text = message.Text;
                MessageText.Visibility = When(message.Text.Length > 0);
                break;
            case IslandMode.Alert when _state.CurrentAlert is { } alert:
                AlertIcon.Text = Glyph(alert.Icon);
                AlertText.Text = alert.Text;
                AlertBar.Visibility = When(alert.Level is not null);
                AlertView.UpdateLayout();
                AlertFill.Width = AlertBar.ActualWidth * Math.Clamp(alert.Level ?? 0, 0, 1);
                break;
        }
    }

    private void RenderWide(DateTime now)
    {
        WideClock.Text = now.ToString("HH:mm", Format.Turkish);
        WideDate.Text = now.ToString("d MMMM dddd", Format.Turkish);

        var media = _state.Media is { } m && !string.IsNullOrWhiteSpace(m.Title) ? m : null;
        WideTitle.Text = media?.Title ?? "Müzik çalmıyor";
        WideArtist.Text = media?.Artist;
        MediaButtons.Visibility = When(media is not null);
        PlayButton.Content = media?.IsPlaying == true ? "\uE769" : "\uE768";

        TimerDone.Visibility = When(_state.IsTimerFinished && !_timer.IsActive);
        TimerPresets.Visibility = When(!_timer.IsActive);
        TimerControls.Visibility = When(_timer.IsActive);
        WideTimer.Text = Format.Countdown(_timer.Remaining);
        PauseButton.Content = _timer.IsPaused ? "\uE768" : "\uE769";
    }

    private void SetWide(bool wide)
    {
        if (_isWide == wide) return;
        _isWide = wide;
        UpdateShape();
    }

    private void UpdateShape()
    {
        var message = !_isWide && _state.Mode == IslandMode.Message;
        Wide.Visibility = When(_isWide);
        MessageView.Visibility = When(message);
        Compact.Visibility = When(!_isWide && !message);
        var size = _isWide ? WideSize : message ? MessageSize : CompactSize;
        if (size == _size) return;
        _size = size;
        Pill.BeginAnimation(WidthProperty, Animate(size.Width));
        Pill.BeginAnimation(HeightProperty, Animate(size.Height));
    }

    private static DoubleAnimation Animate(double to) =>
        new(to, TimeSpan.FromMilliseconds(250)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };

    private static Visibility When(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private static bool IsMail(string app) =>
        ((string[])["mail", "outlook", "posta", "thunderbird"]).Any(k => app.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static string Glyph(string icon) => icon switch
    {
        "volume" => "\uE767",
        "mute" => "\uE74F",
        "charging" => "\uE945",
        "battery" => "\uE83F",
        "lowbattery" => "\uE851",
        "timer" => "\uE916",
        _ => "\uE946",
    };

    private void OnPillSizeChanged(object sender, SizeChangedEventArgs e) =>
        Pill.CornerRadius = new CornerRadius(Math.Min(28, e.NewSize.Height / 2));

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (_size != MessageSize) SetWide(true);
        Refresh();
    }

    private void OnPillClick(object sender, MouseButtonEventArgs e)
    {
        if (_size != MessageSize) return;
        _state.DismissMessage();
        Refresh();
    }

    private async void OnPlayPause(object sender, RoutedEventArgs e) => await _media.PlayPauseAsync();
    private async void OnNext(object sender, RoutedEventArgs e) => await _media.NextAsync();
    private async void OnPrevious(object sender, RoutedEventArgs e) => await _media.PreviousAsync();

    private void OnStartTimer(object sender, RoutedEventArgs e)
    {
        _state.DismissTimerFinished();
        _timer.Start(TimeSpan.FromMinutes(int.Parse((string)((Button)sender).Tag)));
        Refresh();
    }

    private void OnPauseTimer(object sender, RoutedEventArgs e)
    {
        if (_timer.IsPaused) _timer.Resume();
        else _timer.Pause();
        Refresh();
    }

    private void OnCancelTimer(object sender, RoutedEventArgs e)
    {
        _timer.Cancel();
        Refresh();
    }
}
