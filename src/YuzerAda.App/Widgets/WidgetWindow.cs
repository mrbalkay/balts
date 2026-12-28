using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using YuzerAda.App.Interop;
using YuzerAda.App.Services;
using YuzerAda.Core.Layout;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Widgets;

/// <summary>Masaüstü katmanında duran, sürüklenebilir widget çerçevesi. Boyutu içeriğinin boyutudur.</summary>
public sealed class WidgetWindow : Window
{
    private const double Gap = 12;

    private readonly AppSettings _settings;
    private readonly WidgetSettings _own;
    private readonly Action _save;
    private readonly MonitorService _monitors;
    private bool _dragging;

    /// <summary>Bu oturumdaki yer; örtüşme yüzünden kayıtlı yerden farklı olabilir.</summary>
    private (double X, double Y)? _home;

    public WidgetWindow(WidgetKind kind, UserControl content, AppSettings settings, Action save, MonitorService monitors, bool keepPosition)
    {
        (_settings, _save, _monitors) = (settings, save, monitors);
        _own = settings.Widgets.Single(w => w.Kind == kind);
        Kind = kind;
        if (keepPosition && _own is { X: { } x, Y: { } y }) _home = (x, y);

        Title = "Yüzer Ada Widget";
        var scale = settings.WidgetScale;
        (Width, Height) = (content.Width * scale, content.Height * scale);
        content.LayoutTransform = new ScaleTransform(scale, scale);
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        SetResourceReference(ForegroundProperty, "TextBrush");

        var frame = WidgetCard.Wrap(content, scale);
        frame.MouseLeftButtonDown += OnDrag;
        Content = frame;
        // Açılırken kısa bir belirme; sürekli çalışan canlandırma yoktur.
        Loaded += (_, _) => frame.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));

        LocationChanged += (_, _) => { if (_dragging) IsOverIsland(); };
        _monitors.Changed += Place;
        Closed += (_, _) => _monitors.Changed -= Place;
    }

    public WidgetKind Kind { get; }

    /// <summary>Hizalama için diğer açık widget'ların sınırlarını verir.</summary>
    public Func<WidgetWindow, IReadOnlyList<Box>> Neighbours { get; set; } = _ => [];

    public Func<bool> IsOverIsland { get; set; } = () => false;
    public Action ReturnToIsland { get; set; } = () => { };

    private nint Handle => new WindowInteropHelper(this).Handle;

    public Box Bounds => NativeMethods.GetWindowRect(Handle, out var r) ? MonitorService.ToBox(r) : default;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.AddExStyle(Handle, NativeMethods.WS_EX_TOOLWINDOW);
        AttachToDesktop();
        HwndSource.FromHwnd(Handle)!.AddHook(KeepAtBottom);
        Place();
    }

    /// <summary>
    /// Masaüstüne bağlı pencereler "Masaüstünü göster" (Win+D) sırasında görünür kalır.
    /// Gezgin yeniden başlayınca bağ kopar; bu yüzden düzenli olarak denetlenir.
    /// </summary>
    public void AttachToDesktop()
    {
        var desktop = NativeMethods.FindWindow("Progman", null);
        if (Handle == 0 || desktop == 0 || NativeMethods.GetWindow(Handle, NativeMethods.GW_OWNER) == desktop) return;
        NativeMethods.SetWindowLongPtr(Handle, NativeMethods.GWLP_HWNDPARENT, desktop);
        NativeMethods.SendToBottom(Handle);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        // Başka ölçekli ekrana sürüklenirken eski yerine çekilmesin.
        if (!_dragging) Dispatcher.BeginInvoke(Place);
    }

    /// <summary>Kayıtlı yere koyar. Ekran dışındaysa içeri taşır ama kaydı değiştirmez; ekran geri takılınca eski yerine döner.</summary>
    private void Place()
    {
        if (_dragging || Handle == 0 || _monitors.Resolve(_settings.MonitorId) is not { } home) return;
        if (_own.X is null || _own.Y is null)
        {
            var slot = WidgetLayout.DefaultSlot(
                new Box(0, 0, Width * home.Scale, Height * home.Scale), home.WorkArea, Neighbours(this), Gap * home.Scale);
            (_own.X, _own.Y) = (slot.X, slot.Y);
            _save();
        }

        var isFirst = _home is null;
        var (x, y) = _home ??= (_own.X.Value, _own.Y.Value);
        var areas = _monitors.All().Select(m => m.WorkArea).ToList();
        // İlk taşıma pencereyi hedef ekranın ölçeğine geçirir; sınır denetimi yeni boyutla yapılır.
        var target = WidgetLayout.EnsureVisible(Bounds with { X = x, Y = y }, areas);
        NativeMethods.MoveWindow(Handle, target.X, target.Y);
        target = WidgetLayout.EnsureVisible(Bounds with { X = target.X, Y = target.Y }, areas);
        NativeMethods.MoveWindow(Handle, target.X, target.Y);
        // Yalnızca açılışta: sonradan (görev çubuğu, ekran) denetlemek widget'ları birbirinin yerine geçirir.
        if (isFirst) AvoidOverlap(home);
    }

    /// <summary>Boyutu büyüyen widget (yeni sürüm, boyut seçimi) komşusunun üstüne açılmasın. Kayıtlı yer değişmez.</summary>
    private void AvoidOverlap(MonitorInfo home)
    {
        var others = Neighbours(this);
        if (!others.Any(Bounds.Overlaps)) return;
        var slot = WidgetLayout.DefaultSlot(Bounds, home.WorkArea, others, Gap * home.Scale);
        // Hiç boş yer yoksa kullanıcının seçtiği yer korunur.
        if (others.Any(slot.Overlaps)) return;
        NativeMethods.MoveWindow(Handle, slot.X, slot.Y);
        _home = (slot.X, slot.Y);
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (!_settings.WidgetsLocked && e.ButtonState == MouseButtonState.Pressed) Drag();
    }

    /// <summary>Adadan çıkan widget, fare bırakılana kadar imleci izler.</summary>
    public void ContinueDrag()
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed) Drag();
    }

    private void Drag()
    {
        var before = Bounds;
        _dragging = true;
        try { DragMove(); }
        finally { _dragging = false; }
        if (Bounds == before) return;
        if (IsOverIsland())
        {
            ReturnToIsland();
            return;
        }

        var monitors = _monitors.All();
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var snapped = WidgetLayout.EnsureVisible(
            WidgetLayout.Snap(Bounds, [.. monitors.Select(m => m.WorkArea)], Neighbours(this), Gap * scale, Gap * scale),
            [.. monitors.Select(m => m.WorkArea)]);
        NativeMethods.MoveWindow(Handle, snapped.X, snapped.Y);
        (_own.X, _own.Y) = (snapped.X, snapped.Y);
        _home = (snapped.X, snapped.Y);
        _save();
    }

    private static nint KeepAtBottom(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg != NativeMethods.WM_WINDOWPOSCHANGING) return 0;
        var pos = Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(lParam);
        pos.hwndInsertAfter = NativeMethods.HWND_BOTTOM;
        pos.flags &= ~NativeMethods.SWP_NOZORDER;
        Marshal.StructureToPtr(pos, lParam, false);
        return 0;
    }
}
