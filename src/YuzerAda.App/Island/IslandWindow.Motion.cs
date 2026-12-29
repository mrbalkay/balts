using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using YuzerAda.App.Interop;
using YuzerAda.App.Services;
using YuzerAda.Core.Layout;
using YuzerAda.Core.Motion;

namespace YuzerAda.App.Island;

/// <summary>
/// Adanın hareketi. Biçim, yer ve büyüklük yayla değişir: yolda yön değişince ada olduğu yerden, kendi hızıyla döner.
/// Hareket yokken kare olayı dinlenmez; duran ada işlemci harcamaz.
/// </summary>
public partial class IslandWindow
{
    /// <summary>Sönüm ve tepki süresi. Aşma yalnızca kendiliğinden gelen ya da elle itilen harekette vardır.</summary>
    private readonly record struct Pace(double Damping, double Response);

    private static readonly Pace Opening = new(0.82, 0.36);
    private static readonly Pace Arriving = new(0.78, 0.42);
    private static readonly Pace Shrinking = new(1, 0.3);
    private static readonly Pace Resizing = new(1, 0.28);
    private static readonly Pace ByKeyboard = new(1, 0.18); // Kısayolla açan beklemesin.
    private static readonly Pace Tucking = new(1, 0.35);
    private static readonly Pace Flying = new(0.8, 0.4);
    private static readonly Pace Pressing = new(1, 0.16);
    private static readonly Pace Pulse = new(0.75, 0.35);

    private const double Pixel = 0.1;
    private const double Ratio = 0.001;
    private const double PulseSpeed = 9;
    private const double HiddenScale = 0.96;
    private const double HiddenBlur = 8;
    private const double TabStep = 35; // Sekme düğmesinin eni ile aralığı.
    private static readonly TimeSpan Appear = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan Vanish = TimeSpan.FromMilliseconds(110);
    private static readonly IEasingFunction Out = Widgets.Meter.Frozen(new QuinticEase { EasingMode = EasingMode.EaseOut });

    private readonly Spring _width = new(72, Pixel), _height = new(CompactHeight, Pixel);
    private readonly Spring _slideX = new(0, Pixel), _slideY = new(0, Pixel);
    private readonly Spring _lift = new(1, Ratio), _glow = new(0, Pixel);
    private readonly Spring _badgePulse = new(1, Ratio), _downPulse = new(1, Ratio), _iconPulse = new(1, Ratio);
    private readonly Spring _grabX = new(0, Pixel), _grabY = new(0, Pixel);
    private readonly Spring _flightX = new(0, Pixel), _flightY = new(0, Pixel);
    private readonly ScaleTransform _badgeScale = new(), _downScale = new(), _iconScale = new();
    private readonly PointerTrail _trail = new();
    private Spring[] _springs = [];
    private FrameworkElement _view = null!;
    private TimeSpan _lastFrame;
    private bool _isRunning;
    private bool _inFlight;
    private bool _enteredInFlight;
    private bool _byKeyboard;
    private bool _released;
    private bool _caught;
    private int _unreadSeen, _downSeen;

    private void InitializeMotion()
    {
        _springs = [_width, _height, _slideX, _slideY, _lift, _glow, _badgePulse, _downPulse, _iconPulse, _grabX, _grabY, _flightX, _flightY];
        _view = Compact;
        foreach (var view in new FrameworkElement[] { Compact, MessageView, Wide })
        {
            view.RenderTransformOrigin = new Point(0.5, 0);
            view.RenderTransform = new ScaleTransform();
            if (view != _view) SetView(view, shown: false);
        }
        foreach (var (element, scale) in new (FrameworkElement, ScaleTransform)[] { (Badge, _badgeScale), (DownBadge, _downScale), (MessageIcon, _iconScale) })
        {
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = scale;
        }
    }

    /// <summary>Kullanıcı ya da Windows hareketi azalttıysa ada yerine hemen geçer, içerik yalnızca belirir.</summary>
    private bool IsFluid => IsVisible && Look.FluidMotion && SystemParameters.ClientAreaAnimation;

    private void Go(Spring spring, double target, Pace pace)
    {
        if (!IsFluid)
        {
            spring.Snap(target);
            ApplyMotion();
            return;
        }
        spring.To(target, pace.Damping, pace.Response);
        Run();
    }

    private void PulseOnce(Spring spring)
    {
        if (!IsFluid || spring.Value > 1.1) return; // Art arda gelen bildirimler rozeti şişirmesin.
        spring.Kick(Math.Max(0, PulseSpeed - spring.Velocity), Pulse.Damping, Pulse.Response);
        Run();
    }

    private void Run()
    {
        if (_isRunning) return;
        _isRunning = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastFrame) return; // Aynı kare için birden çok kez çağrılabilir.
        // İlk karede ve arayüz takılınca hareket atlamasın, kaldığı yerden sürsün.
        var seconds = _lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Min((now - _lastFrame).TotalSeconds, 0.05);
        _lastFrame = now;
        var followed = !_grabX.IsSettled || !_grabY.IsSettled;
        var moving = false;
        foreach (var spring in _springs) moving |= spring.Step(seconds);
        if (_isMoving && followed) FollowPointer();
        if (_inFlight) Fly();
        ApplyMotion();
        if (moving || _springs.Any(s => !s.IsSettled)) return; // Uçuş biterken yeni bir hareket başlamış olabilir.
        _isRunning = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private void ApplyMotion()
    {
        Pill.Width = Math.Max(CompactHeight, _width.Value);
        Pill.Height = Math.Max(CompactHeight, _height.Value);
        (Slide.X, Slide.Y) = (_slideX.Value, _slideY.Value);
        // Taşınırken ada büyür; basılınca yalnızca içi küçülür, kenarından tıklanan ada farenin altından çekilmez.
        Lift.ScaleX = Lift.ScaleY = Math.Max(1, _lift.Value);
        Press.ScaleX = Press.ScaleY = Math.Min(1, _lift.Value);
        TabGlowSlide.X = _glow.Value;
        _badgeScale.ScaleX = _badgeScale.ScaleY = _badgePulse.Value;
        _downScale.ScaleX = _downScale.ScaleY = _downPulse.Value;
        _iconScale.ScaleX = _iconScale.ScaleY = _iconPulse.Value;
    }

    /// <summary>Pencere gizlenmeden önce her şey son hâline gelir; gizli pencerede hareket ilerlemez.</summary>
    private void FinishMotion()
    {
        Reposition(); // Uçuyorsa konacağı yere geçer.
        foreach (var spring in _springs) spring.Snap(spring.Target);
        ApplyMotion();
        foreach (var view in new FrameworkElement[] { Compact, MessageView, Wide }) SetView(view, view == _view);
        if (!_isWide) TabHost.Content = null;
    }

    /// <summary>Kapalı ada, tek satır ve geniş görünüm arasında geçiş: eskisi çabucak silinir, yenisi netleşerek belirir.</summary>
    private void ShowView(FrameworkElement view)
    {
        if (view == _view) return;
        var old = _view;
        _view = view;
        if (IsVisible)
        {
            old.IsHitTestVisible = false;
            Morph(old, shown: false, Vanish, () =>
            {
                if (_view != old) Hidden(old); // Bu arada yeniden açılmış olabilir.
            });
            Reveal(view);
        }
        else
        {
            SetView(old, shown: false);
            SetView(view, shown: true);
            Hidden(old);
        }
    }

    private void Hidden(FrameworkElement view)
    {
        view.Visibility = Visibility.Collapsed;
        if (view == Wide) TabHost.Content = null; // Görünmeyen widget arka planda çalışmasın.
    }

    private void Reveal(FrameworkElement view)
    {
        view.Visibility = Visibility.Visible;
        view.IsHitTestVisible = true;
        Morph(view, shown: true, _byKeyboard ? Vanish : Appear, null);
    }

    private static void SetView(FrameworkElement view, bool shown)
    {
        var scale = (ScaleTransform)view.RenderTransform;
        view.BeginAnimation(OpacityProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        view.Effect = null;
        view.Opacity = shown ? 1 : 0;
        scale.ScaleX = scale.ScaleY = shown ? 1 : HiddenScale;
        view.IsHitTestVisible = shown;
        view.Visibility = When(shown);
    }

    /// <summary>Her zaman ekrandaki değerden başlar; yarıda kesilen geçiş sıçramaz.</summary>
    private void Morph(FrameworkElement view, bool shown, TimeSpan time, Action? done)
    {
        var fade = Animate(shown ? 1 : 0, time);
        if (done is not null) fade.Completed += (_, _) => done();
        view.BeginAnimation(OpacityProperty, fade);
        var scale = (ScaleTransform)view.RenderTransform;
        var size = Animate(shown || !IsFluid ? 1 : HiddenScale, IsFluid ? time : TimeSpan.Zero);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, size);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, size);

        // Bulanıklığı ekran kartı çizer; kart yoksa işlemciye yük olmasın.
        if (!IsFluid || _byKeyboard || RenderCapability.Tier >> 16 == 0)
        {
            view.Effect = null;
            return;
        }
        var blur = view.Effect as BlurEffect ?? new BlurEffect { Radius = shown ? HiddenBlur : 0, RenderingBias = RenderingBias.Performance };
        view.Effect = blur;
        var clear = Animate(shown ? 0 : HiddenBlur, time);
        clear.Completed += (_, _) =>
        {
            if (view.Effect == blur && (_view == view) == shown) view.Effect = null; // Duran yazı hep net çizilsin.
        };
        blur.BeginAnimation(BlurEffect.RadiusProperty, clear);
    }

    /// <summary>Fareyle seçilen sekmenin içeriği, düğmesinin olduğu yandan gelir.</summary>
    private void SlideTab(int direction)
    {
        if (!IsFluid || direction == 0) return;
        var slide = new TranslateTransform();
        TabHost.RenderTransform = slide;
        slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(12 * direction, 0, Appear) { EasingFunction = Out });
        TabHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, Appear) { EasingFunction = Out });
    }

    private void MoveGlow(bool animate)
    {
        var place = TabBar.Children.IndexOf(_tabButtons[_tab]);
        TabGlow.Visibility = When(place >= 0);
        if (place < 0) return;
        if (animate) Go(_glow, place * TabStep, Resizing);
        else
        {
            _glow.Snap(place * TabStep);
            ApplyMotion();
        }
    }

    private static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    /// <summary>Ada tutulduğu yerden farenin altına kayarak küçülür; bir anda sıçramaz.</summary>
    private void Grab()
    {
        _trail.Clear();
        _released = _caught = false;
        _grabX.Snap(0);
        _grabY.Snap(0);
        Go(_lift, 1.04, Resizing);
        if (!IsFluid || _monitor is not { } m || !NativeMethods.GetCursorPos(out var p)) return;
        var window = WindowBox(m);
        _grabX.Snap(window.X + WindowSize.Width / 2 + _slideX.Value - (p.X - m.WorkArea.X) / Unit(m));
        _grabY.Snap(window.Y + IslandPlacement.Gap + _slideY.Value - ((p.Y - m.WorkArea.Y) / Unit(m) - _size.Height / 2));
        Go(_grabX, 0, Resizing);
        Go(_grabY, 0, Resizing);
    }

    /// <summary>Savrulan ada elin hızıyla sürer; yavaşlayarak duracağı yere en yakın oturma noktasına varır.</summary>
    private void Throw()
    {
        if (!IsFluid || !_released || _monitor is not { } m) return;
        var (vx, vy) = _trail.Velocity(Now);
        (vx, vy) = (vx / Unit(m), vy / Unit(m));
        var thrown = Momentum.IsThrow(vx, vy);
        // Ada henüz farenin altına varmadıysa yolu tamamlar; varış farenin yerinden hesaplanır.
        if (!thrown && _grabX.IsSettled && _grabY.IsSettled) return;
        if (!thrown) (vx, vy) = (0, 0);
        var (behindX, behindY) = (_grabX.Value, _grabY.Value);
        var pace = thrown ? Flying : Resizing;
        var (area, island, from) = (Area(m), _ctx.Settings.Island, PillBox(m, _size));
        (island.X, island.Y) = IslandPlacement.FromDrop(from.CenterX - behindX + Momentum.Travel(vx), from.Y - behindY + Momentum.Travel(vy), area);
        var to = PillBox(m, _size);
        _flightX.Snap(from.CenterX);
        _flightY.Snap(from.Y);
        _flightX.To(to.CenterX, pace.Damping, pace.Response);
        _flightY.To(to.Y, pace.Damping, pace.Response);
        _flightX.Kick(vx + _grabX.Velocity, pace.Damping, pace.Response);
        _flightY.Kick(vy + _grabY.Velocity, pace.Damping, pace.Response);
        _grabX.Snap(0);
        _grabY.Snap(0);
        (_inFlight, _enteredInFlight) = (true, false);
        Run();
    }

    private void Fly()
    {
        var landed = _flightX.IsSettled && _flightY.IsSettled && _width.IsSettled && _height.IsSettled;
        if (landed) _inFlight = false; // Son kare, ayarlarda saklanan kesin yere koyar.
        PlaceWindow();
        if (landed && _enteredInFlight && Pill.IsMouseOver) OpenByPointer();
    }

    private void StopFlight()
    {
        _inFlight = false;
        _flightX.Snap(_flightX.Value);
        _flightY.Snap(_flightY.Value);
    }

    /// <summary>Havadaki ada tutulunca olduğu yerde durur.</summary>
    private void Catch()
    {
        if (!_inFlight || _monitor is not { } m) return;
        var (x, y) = Place(m);
        StopFlight();
        (_ctx.Settings.Island.X, _ctx.Settings.Island.Y) = (Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
        _ctx.Save();
    }

    /// <summary>Adanın şu anki yeri: uçarken yolda olduğu nokta, yoksa ayarlardaki.</summary>
    private (double X, double Y) Place(MonitorInfo m)
    {
        var (island, area) = (_ctx.Settings.Island, Area(m));
        return _inFlight ? (_flightX.Value / area.Width, _flightY.Value / area.Height) : (island.X, island.Y);
    }

    private static DoubleAnimation Animate(double to, TimeSpan time) => new(to, time) { EasingFunction = Out };
}
