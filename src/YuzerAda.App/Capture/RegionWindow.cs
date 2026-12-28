using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YuzerAda.App.Interop;
using YuzerAda.Core.Capture;
using YuzerAda.Core.Layout;

namespace YuzerAda.App.Capture;

/// <summary>
/// Donmuş ekran görüntüsünün üstünde bölge seçtirir: sürükleyince bölge, tıklayınca altındaki pencere alınır.
/// Bütün ekranları kaplayan tek penceredir; çizim fiziksel pikselle yapılır.
/// </summary>
internal sealed class RegionWindow : Window
{
    private const int ClickSlack = 4;
    private const int LensPixels = 17, LensZoom = 8;

    private static readonly Brush Shade = Frozen(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)));
    private static readonly Brush Panel = Frozen(new SolidColorBrush(Color.FromArgb(0xE6, 0x1A, 0x1C, 0x21)));
    private static readonly Brush Accent = Frozen(new SolidColorBrush(Color.FromRgb(0x7A, 0xA2, 0xFF)));

    private readonly BitmapSource _image;
    private readonly Box _screen;
    private readonly IReadOnlyList<Box> _windows;
    private readonly IReadOnlyList<Box> _monitors;
    private readonly TaskCompletionSource<Box?> _done = new();
    private readonly Overlay _overlay;
    private Dot _mouse;
    private Dot? _start;
    private double _scale = 1;

    /// <param name="screen">Görüntünün ekrandaki yeri.</param>
    private RegionWindow(BitmapSource image, Box screen, IReadOnlyList<Box> windows, IReadOnlyList<Box> monitors)
    {
        (_image, _screen, _windows, _monitors) = (image, screen, windows, monitors);
        Title = "Ekran görüntüsü: bölge seç";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Black;
        Cursor = Cursors.Cross;
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Content = _overlay = new Overlay(this);
        Deactivated += (_, _) => Finish(null); // Başka programa geçildi; ekran donmuş kalmasın.
        Closed += (_, _) => _done.TrySetResult(null);
    }

    /// <summary>Seçilen bölge ekran pikseliyle; vazgeçildiyse null.</summary>
    public static Task<Box?> PickAsync(BitmapSource image, Box screen, IReadOnlyList<Box> windows, IReadOnlyList<Box> monitors)
    {
        var window = new RegionWindow(image, screen, windows, monitors);
        window.Show();
        window.Activate();
        return window._done.Task;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.AddExStyle(new WindowInteropHelper(this).Handle, NativeMethods.WS_EX_TOOLWINDOW);
        Cover();
        ReadMouse();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(Cover); // WPF pencereyi yeni ölçeğe göre büyütür; yeniden ekranlara oturtulur.
    }

    private void Cover()
    {
        _scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        NativeMethods.SetWindowPos(new WindowInteropHelper(this).Handle, 0, (int)_screen.X, (int)_screen.Y, (int)_screen.Width, (int)_screen.Height,
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        _overlay.InvalidateVisual();
    }

    private void ReadMouse()
    {
        if (NativeMethods.GetCursorPos(out var p)) _mouse = new Dot(p.X, p.Y);
        _overlay.InvalidateVisual();
    }

    /// <summary>Düğmeye basıldığı ya da bırakıldığı andaki yer. Hızlı sürüklemede ileti gecikir; farenin şimdiki yeri kenarı kaydırırdı.</summary>
    private void ReadClick()
    {
        var p = NativeMethods.GetMessagePos();
        _mouse = new Dot((short)(p & 0xFFFF), (short)(p >> 16));
        _overlay.InvalidateVisual();
    }

    /// <summary>Şu an seçili görünen alan: sürükleniyorsa bölge, değilse farenin altındaki pencere ya da ekran.</summary>
    private Box? Current() => _start is { } start && IsDrag(start)
        // Uçtaki piksel de alınır; ekranın son sütununa kadar seçilebilsin.
        ? ShotMath.Intersect(ShotMath.Between(start, _mouse) is var b ? new Box(b.X, b.Y, b.Width + 1, b.Height + 1) : default, _screen)
        : (ShotFiles.WindowAt(_windows, _mouse) ?? ShotFiles.WindowAt(_monitors, _mouse)) is { } hit ? ShotMath.Intersect(hit, _screen) : null;

    private bool IsDrag(Dot start) => Math.Abs(start.X - _mouse.X) > ClickSlack || Math.Abs(start.Y - _mouse.Y) > ClickSlack;

    protected override void OnMouseMove(MouseEventArgs e) => ReadMouse();

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ReadClick();
        _start = _mouse;
        CaptureMouse();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_start is null) return; // Seçim başlamadan önce basılmış tuşun bırakılışı.
        ReadClick();
        var area = Current();
        ReleaseMouseCapture();
        Finish(area);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        if (_start is null) Finish(null);
        else
        {
            _start = null; // Yanlış yerden başlanan seçim bırakılır, yeniden başlanır.
            ReleaseMouseCapture();
            ReadMouse();
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled = true;
        var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? 10 : 1;
        var (dx, dy) = e.Key switch { Key.Left => (-step, 0), Key.Right => (step, 0), Key.Up => (0, -step), Key.Down => (0, step), _ => (0, 0) };
        if (e.Key == Key.Escape) Finish(null);
        else if (e.Key == Key.Enter) Finish(Current());
        else if ((dx, dy) != (0, 0))
        {
            // Fare piksel piksel oynatılır; ince ayar elle yapılamaz.
            NativeMethods.SetCursorPos((int)_mouse.X + dx, (int)_mouse.Y + dy);
            ReadMouse();
        }
        else e.Handled = false;
    }

    private void Finish(Box? area)
    {
        if (!_done.TrySetResult(area is { Width: >= 1, Height: >= 1 } ? area : null)) return;
        Close();
    }

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    private sealed class Overlay : FrameworkElement
    {
        private readonly RegionWindow _w;

        public Overlay(RegionWindow window)
        {
            _w = window;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var (screen, scale) = (_w._screen, _w._scale);
            dc.PushTransform(new ScaleTransform(1 / scale, 1 / scale));
            var whole = new Rect(0, 0, screen.Width, screen.Height);
            dc.DrawImage(_w._image, whole);

            var selected = _w.Current() is { } c ? new Rect(c.X - screen.X, c.Y - screen.Y, c.Width, c.Height) : Rect.Empty;
            if (selected.IsEmpty) dc.DrawRectangle(Shade, null, whole);
            else
            {
                dc.DrawRectangle(Shade, null, new Rect(0, 0, whole.Width, selected.Top));
                dc.DrawRectangle(Shade, null, new Rect(0, selected.Bottom, whole.Width, Math.Max(0, whole.Height - selected.Bottom)));
                dc.DrawRectangle(Shade, null, new Rect(0, selected.Top, selected.Left, selected.Height));
                dc.DrawRectangle(Shade, null, new Rect(selected.Right, selected.Top, Math.Max(0, whole.Width - selected.Right), selected.Height));
                var line = Math.Max(2, Math.Round(2 * scale));
                dc.DrawRectangle(null, new Pen(Accent, line), Rect.Inflate(selected, line / 2, line / 2));
            }
            Lens(dc, selected, scale);
            dc.Pop();
        }

        /// <summary>Farenin yanındaki büyüteç, seçilen boyut ve ipucu. Farenin bulunduğu ekranın dışına taşmaz.</summary>
        private void Lens(DrawingContext dc, Rect selected, double scale)
        {
            var (screen, mouse) = (_w._screen, _w._mouse);
            var monitor = ShotFiles.WindowAt(_w._monitors, mouse) ?? screen;
            FormattedText Text(string text, double size, Brush brush) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), size * scale, brush, 1);
            var size = Text(selected.IsEmpty ? "" : $"{selected.Width:0} × {selected.Height:0}", 13, Brushes.White);
            var hint = Text("Sürükle: bölge · Tıkla: pencere\nEsc: vazgeç · Oklar: 1 piksel", 11, Brushes.LightGray);

            double pad = 8 * scale, lens = LensPixels * LensZoom * scale;
            double width = Math.Max(lens, hint.Width) + 2 * pad, height = lens + size.Height + hint.Height + 3.5 * pad, gap = 24 * scale;
            var x = mouse.X + gap + width > monitor.Right ? mouse.X - gap - width : mouse.X + gap;
            var y = mouse.Y + gap + height > monitor.Bottom ? mouse.Y - gap - height : mouse.Y + gap;
            x = Math.Max(x, monitor.X) - screen.X;
            y = Math.Max(y, monitor.Y) - screen.Y;
            dc.DrawRoundedRectangle(Panel, null, new Rect(x, y, width, height), pad, pad);

            // Görüntünün kenarında büyütecin dışarıda kalan kısmı boş çizilir.
            int left = (int)(mouse.X - screen.X) - LensPixels / 2, top = (int)(mouse.Y - screen.Y) - LensPixels / 2;
            int fromX = Math.Max(left, 0), fromY = Math.Max(top, 0);
            int toX = Math.Min(left + LensPixels, _w._image.PixelWidth), toY = Math.Min(top + LensPixels, _w._image.PixelHeight);
            double lx = x + (width - lens) / 2, ly = y + pad, cell = lens / LensPixels;
            if (toX > fromX && toY > fromY)
                dc.DrawImage(new CroppedBitmap(_w._image, new Int32Rect(fromX, fromY, toX - fromX, toY - fromY)),
                    new Rect(lx + (fromX - left) * cell, ly + (fromY - top) * cell, (toX - fromX) * cell, (toY - fromY) * cell));
            var middle = LensPixels / 2 * cell;
            dc.DrawRectangle(null, new Pen(Accent, scale), new Rect(lx + middle, ly + middle, cell, cell));
            dc.DrawText(size, new Point(x + (width - size.Width) / 2, ly + lens + pad / 2));
            hint.TextAlignment = TextAlignment.Left;
            dc.DrawText(hint, new Point(x + pad, ly + lens + pad + size.Height));
        }
    }
}
