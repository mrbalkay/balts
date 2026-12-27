using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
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
    private bool _placed;

    public WidgetWindow(WidgetKind kind, UserControl content, AppSettings settings, Action save, MonitorService monitors)
    {
        (_settings, _save, _monitors) = (settings, save, monitors);
        _own = settings.Widgets.Single(w => w.Kind == kind);
        Kind = kind;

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

        var frame = new Border { CornerRadius = new CornerRadius(16 * scale), Child = content };
        frame.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
        frame.MouseLeftButtonDown += OnDrag;
        Content = frame;

        _monitors.Changed += Place;
        Closed += (_, _) => _monitors.Changed -= Place;
    }

    public WidgetKind Kind { get; }

    /// <summary>Hizalama için diğer açık widget'ların sınırlarını verir.</summary>
    public Func<WidgetWindow, IReadOnlyList<Box>> Neighbours { get; set; } = _ => [];

    private nint Handle => new WindowInteropHelper(this).Handle;

    public Box Bounds => NativeMethods.GetWindowRect(Handle, out var r) ? MonitorService.ToBox(r) : default;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.AddExStyle(Handle, NativeMethods.WS_EX_TOOLWINDOW);
        // Masaüstüne bağlı pencereler "Masaüstünü göster" (Win+D) sırasında görünür kalır.
        var desktop = NativeMethods.FindWindow("Progman", null);
        if (desktop != 0) NativeMethods.SetWindowLongPtr(Handle, NativeMethods.GWLP_HWNDPARENT, desktop);
        HwndSource.FromHwnd(Handle)!.AddHook(KeepAtBottom);
        Place();
        ContentRendered += (_, _) => NativeMethods.SendToBottom(Handle);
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

        var areas = _monitors.All().Select(m => m.WorkArea).ToList();
        // İlk taşıma pencereyi hedef ekranın ölçeğine geçirir; sınır denetimi yeni boyutla yapılır.
        var target = WidgetLayout.EnsureVisible(Bounds with { X = _own.X.Value, Y = _own.Y.Value }, areas);
        NativeMethods.MoveWindow(Handle, target.X, target.Y);
        target = WidgetLayout.EnsureVisible(Bounds with { X = target.X, Y = target.Y }, areas);
        NativeMethods.MoveWindow(Handle, target.X, target.Y);
        AvoidOverlap(home);
    }

    /// <summary>Boyutu büyüyen widget (yeni sürüm, boyut seçimi) komşusunun üstüne açılmasın. Kayıtlı yer değişmez.</summary>
    private void AvoidOverlap(MonitorInfo home)
    {
        if (_placed) return;
        _placed = true;
        var others = Neighbours(this);
        if (!others.Any(Bounds.Overlaps)) return;
        var slot = WidgetLayout.DefaultSlot(Bounds, home.WorkArea, others, Gap * home.Scale);
        // Hiç boş yer yoksa kullanıcının seçtiği yer korunur.
        if (!others.Any(slot.Overlaps)) NativeMethods.MoveWindow(Handle, slot.X, slot.Y);
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (_settings.WidgetsLocked || e.ButtonState != MouseButtonState.Pressed) return;
        var before = Bounds;
        _dragging = true;
        try { DragMove(); }
        finally { _dragging = false; }
        if (Bounds == before) return;

        var monitors = _monitors.All();
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var snapped = WidgetLayout.EnsureVisible(
            WidgetLayout.Snap(Bounds, [.. monitors.Select(m => m.WorkArea)], Neighbours(this), Gap * scale, Gap * scale),
            [.. monitors.Select(m => m.WorkArea)]);
        NativeMethods.MoveWindow(Handle, snapped.X, snapped.Y);
        (_own.X, _own.Y) = (snapped.X, snapped.Y);
        _save();
    }

    private static nint KeepAtBottom(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg != NativeMethods.WM_WINDOWPOSCHANGING) return 0;
        var pos = Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(lParam);
        // Yalnızca öne gelme (tıklama, etkinleşme) engellenir. Windows, masaüstüyle birlikte taşırken belirli bir pencere
        // verir; onu da değiştirmek ikinci Win+D'de widget'ları duvar kâğıdının altına düşürür.
        if ((pos.flags & NativeMethods.SWP_NOZORDER) != 0 || pos.hwndInsertAfter != 0) return 0;
        pos.hwndInsertAfter = NativeMethods.HWND_BOTTOM;
        Marshal.StructureToPtr(pos, lParam, false);
        return 0;
    }
}
