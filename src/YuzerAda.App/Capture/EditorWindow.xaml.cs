using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;
using Microsoft.Win32;
using YuzerAda.App.Services;
using YuzerAda.App.Themes;
using YuzerAda.Core.Capture;
using YuzerAda.Core.Look;

namespace YuzerAda.App.Capture;

/// <summary>Ekran görüntüsüne ok, çerçeve, yazı ve numara koyar, bilgileri gizler, kırpar; kopyalar, kaydeder, yazdırır.</summary>
public partial class EditorWindow : Window
{
    private static readonly string[] Palette = ["#E53935", "#FB8C00", "#FDD835", "#43A047", "#1E88E5", "#8E24AA", "#000000", "#FFFFFF"];

    // Simgeler 16×16'lık çizimlerdir; Windows'un simge yazı tipinde çoğunun karşılığı yoktur.
    private static readonly (ShotTool Tool, string Name, Key Key, string Icon)[] AllTools =
    [
        (ShotTool.Select, "Seç ve taşı", Key.V, "M3,1 L13,9 L8.5,9.5 L11,14 L9,15 L6.6,10.5 L3,13.5 Z"),
        (ShotTool.Arrow, "Ok", Key.O, "M2,14 L13,3 M7,3 L13,3 L13,9"),
        (ShotTool.Rectangle, "Çerçeve", Key.C, "M2,3 L14,3 L14,13 L2,13 Z"),
        (ShotTool.Ellipse, "Daire", Key.D, "M2,8 A6,5.5 0 1 1 14,8 A6,5.5 0 1 1 2,8 Z"),
        (ShotTool.Line, "Çizgi", Key.L, "M2,14 L14,2"),
        (ShotTool.Pen, "Kalem", Key.K, "M2,12 C4,2 7,2 7,8 C7,14 10,14 14,4"),
        (ShotTool.Highlight, "Vurgula", Key.F, "M2,5 L14,5 M2,8 L14,8 M2,11 L14,11"),
        (ShotTool.Text, "Yazı", Key.Y, "M3,3 L13,3 M8,3 L8,14 M3,3 L3,5 M13,3 L13,5"),
        (ShotTool.Number, "Numara", Key.N, "M2,8 A6,6 0 1 1 14,8 A6,6 0 1 1 2,8 Z M6.5,6.5 L8.3,5 L8.3,11"),
        (ShotTool.Blur, "Gizle (karele)", Key.G, "M2,2 H6 V6 H2 Z M10,2 H14 V6 H10 Z M6,6 H10 V10 H6 Z M2,10 H6 V14 H2 Z M10,10 H14 V14 H10 Z"),
        (ShotTool.Crop, "Kırp", Key.R, "M4,1 L4,12 L15,12 M1,4 L12,4 L12,15"),
    ];

    private readonly ShotDocument _shot;
    private readonly ShotRenderer _renderer;
    private readonly ShotSettings _settings;
    private readonly Action _save;
    private readonly string _name;
    private bool _fit = true;
    private bool _unsaved;
    private bool _loading = true;
    private Dot _textAt;
    private ShotMark? _widening; // Kalınlık çubuğuyla değiştirilmekte olan işaret.

    /// <summary>Oturum kapanıyor: soru sorulamaz.</summary>
    public static bool IsSessionEnding { get; set; }

    /// <summary>
    /// Uygulama kapanmadan önce açık düzenleyicileri kapatır. WPF kapanırken "Hayır" yanıtını dinlemediği için önceden sorulur.
    /// Kullanıcı birini kapatmak istemezse false.
    /// </summary>
    public static bool CloseAll()
    {
        foreach (var editor in Application.Current.Windows.OfType<EditorWindow>().ToList())
        {
            editor.Close();
            if (editor.IsVisible) return false;
        }
        return true;
    }

    public EditorWindow(BitmapSource image, ShotSettings settings, Action save, DateTime taken)
    {
        (_settings, _save) = (settings, save);
        _shot = new ShotDocument(image.PixelWidth, image.PixelHeight);
        _renderer = new ShotRenderer(image);
        _name = ShotFiles.Name(taken, _ => false);
        InitializeComponent();
        Canvas.Open(_shot, _renderer);
        Canvas.TextRequested += StartText;
        (Canvas.Color, Canvas.LineWidth) = (settings.Color, settings.Width);
        WidthSlider.Value = settings.Width;

        foreach (var (tool, name, key, icon) in AllTools) Tools.Children.Add(ToolButton(tool, name, key, icon));
        foreach (var color in Palette) Colors.Children.Add(Swatch(color));
        _shot.Changed += () =>
        {
            _unsaved = true;
            _widening = null;
            Fit();
            ShowState();
        };

        // Görüntü sığıyorsa pencere onun kadar açılır, sığmıyorsa çalışma alanını taşmaz.
        var area = SystemParameters.WorkArea;
        Width = Math.Clamp(image.PixelWidth + 80, 860, Math.Max(860, area.Width * 0.92));
        Height = Math.Clamp(image.PixelHeight + 180, 420, Math.Max(420, area.Height * 0.92));
        Pick(ShotTool.Arrow);
        ShowState();
        _loading = false;
        Say("Bir araç seçip görüntünün üstünde sürükle");
    }

    private Button ToolButton(ShotTool tool, string name, Key key, string icon)
    {
        var path = new System.Windows.Shapes.Path { Data = Geometry.Parse(icon), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 16, Height = 16 };
        path.SetResourceReference(tool == ShotTool.Blur ? Shape.FillProperty : Shape.StrokeProperty, "TextBrush");
        var button = new Button { Style = (Style)FindResource("Tool"), Content = path, Tag = tool, ToolTip = $"{name} ({key})" };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => Pick(tool);
        return button;
    }

    private Button Swatch(string color)
    {
        var dot = new Ellipse { Width = 18, Height = 18, Fill = ThemeManager.Brush(Rgb.Parse(color)!.Value), StrokeThickness = 1 };
        dot.SetResourceReference(Shape.StrokeProperty, "MutedBrush");
        var button = new Button { Style = (Style)FindResource("Tool"), MinWidth = 26, Content = dot, Tag = color, ToolTip = color };
        AutomationProperties.SetName(button, "Renk " + color);
        button.Click += (_, _) =>
        {
            Canvas.Color = _settings.Color = color;
            Restyle(m => m with { Color = color });
            ShowState();
        };
        return button;
    }

    private void Pick(ShotTool tool)
    {
        FinishText();
        Canvas.CancelDrawing();
        Canvas.Tool = tool;
        Canvas.Cursor = tool == ShotTool.Select ? Cursors.Arrow : tool == ShotTool.Text ? Cursors.IBeam : Cursors.Cross;
        if (tool != ShotTool.Select) Canvas.Selected = null;
        ShowState();
    }

    /// <summary>Renk ya da kalınlık değişince seçili işaret de değişir.</summary>
    private void Restyle(Func<ShotMark, ShotMark> change, bool continues = false)
    {
        if (Canvas.Selected is not { } mark) return;
        var next = change(mark);
        if (next == mark) return;
        if (next.Tool == ShotTool.Text) next = next with { Points = [next.Points[0], ShotRenderer.Corner(next.Points[0], next.Text, next.Width)] };
        _shot.Replace(mark, next, continues && ReferenceEquals(mark, _widening));
        _widening = continues ? next : null;
        Canvas.Selected = next;
    }

    private void ShowState()
    {
        foreach (Button b in Tools.Children)
        {
            if ((ShotTool)b.Tag == Canvas.Tool) b.SetResourceReference(BackgroundProperty, "LineBrush");
            else b.ClearValue(BackgroundProperty);
        }
        foreach (Button b in Colors.Children)
        {
            if ((string)b.Tag == Canvas.Color) b.SetResourceReference(BackgroundProperty, "LineBrush");
            else b.ClearValue(BackgroundProperty);
        }
        (UndoButton.IsEnabled, RedoButton.IsEnabled) = (_shot.CanUndo, _shot.CanRedo);
        Title = $"Ekran görüntüsü · {_shot.Crop.Width:0} × {_shot.Crop.Height:0}";
    }

    private void Say(string text) => Status.ToolTip = Status.Text = text;

    // ── Boyut ────────────────────────────────────────────────────────────────

    private void Fit()
    {
        if (!_fit || Scroller.ActualWidth <= 0) return;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double width = Math.Max(50, Scroller.ActualWidth - 20) * scale, height = Math.Max(50, Scroller.ActualHeight - 20) * scale;
        Canvas.Zoom = Math.Min(1, Math.Min(width / _shot.Crop.Width, height / _shot.Crop.Height));
    }

    private void OnRoomChanged(object sender, SizeChangedEventArgs e) => Fit();

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Shift)
        {
            e.Handled = true;
            Scroller.ScrollToHorizontalOffset(Scroller.HorizontalOffset - e.Delta);
            return;
        }
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        e.Handled = true;
        FinishText();
        _fit = false;
        // Farenin altındaki nokta yerinde kalır.
        var (at, view, before) = (e.GetPosition(Canvas), e.GetPosition(Scroller), Canvas.Zoom);
        Dispatcher.BeginInvoke(() =>
        {
            Scroller.UpdateLayout();
            var moved = Canvas.TranslatePoint(new Point(at.X * Canvas.Zoom / before, at.Y * Canvas.Zoom / before), Scroller);
            Scroller.ScrollToHorizontalOffset(Scroller.HorizontalOffset + moved.X - view.X);
            Scroller.ScrollToVerticalOffset(Scroller.VerticalOffset + moved.Y - view.Y);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
        Canvas.Zoom = Math.Clamp(Canvas.Zoom * (e.Delta > 0 ? 1.25 : 0.8), 0.1, 8);
        Say($"Yakınlık %{Canvas.Zoom * 100:0} · Ctrl+0: pencereye sığdır");
    }

    // ── Yazı ─────────────────────────────────────────────────────────────────

    private void StartText(Dot at)
    {
        if (TextEntry.IsVisible)
        {
            FinishText(); // Başka yere tıklamak yazıyı bitirir, yenisini başlatmaz.
            return;
        }
        _textAt = at;
        var p = Canvas.ToView(at);
        TextEntry.Margin = new Thickness(p.X, p.Y, 0, 0);
        TextEntry.FontSize = Math.Max(8, ShotMath.FontSize(Canvas.LineWidth) * Canvas.Zoom / VisualTreeHelper.GetDpi(this).DpiScaleX);
        TextEntry.Clear();
        TextEntry.Visibility = Visibility.Visible;
        // Tıklama bitince odak alınır; yoksa kutu açılır açılmaz odağı yitirip kapanır.
        Dispatcher.BeginInvoke(() => TextEntry.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void FinishText()
    {
        if (TextEntry is null || !TextEntry.IsVisible) return;
        var text = TextEntry.Text.Trim();
        TextEntry.Visibility = Visibility.Collapsed;
        if (text.Length > 0) _shot.Add(new ShotMark(ShotTool.Text, [_textAt, ShotRenderer.Corner(_textAt, text, Canvas.LineWidth)], Canvas.Color, Canvas.LineWidth, text));
    }

    private void OnTextKey(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        e.Handled = true;
        if (e.Key == Key.Escape) TextEntry.Clear();
        FinishText();
    }

    private void OnTextLeft(object sender, KeyboardFocusChangedEventArgs e) => FinishText();

    // ── Komutlar ─────────────────────────────────────────────────────────────

    private void OnWidth(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        Canvas.LineWidth = _settings.Width = e.NewValue;
        Restyle(m => m with { Width = e.NewValue }, continues: true);
    }

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        if (!Canvas.CancelDrawing()) _shot.Undo();
    }

    private void OnRedo(object sender, RoutedEventArgs e) => _shot.Redo();

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Canvas.Selected is { } mark) _shot.Remove(mark);
        else Say("Önce “Seç ve taşı” ile bir işarete tıkla");
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (!ScreenshotService.TryCopy(Finished()))
        {
            Say("Pano başka bir programın elinde; yeniden dene.");
            return;
        }
        _unsaved = false;
        Say("Kopyalandı");
    }

    private void OnSave(object sender, RoutedEventArgs e) => SaveToFolder();

    private void OnSaveAs(object sender, RoutedEventArgs e)
    {
        FinishText();
        var dialog = new SaveFileDialog { Title = "Ekran görüntüsünü kaydet", FileName = Path.GetFileNameWithoutExtension(_name), DefaultExt = ".png", Filter = "PNG resmi (*.png)|*.png|JPEG resmi (*.jpg)|*.jpg", InitialDirectory = ScreenshotService.ReadyFolder(_settings) };
        if (dialog.ShowDialog(this) == true) Write(() => dialog.FilterIndex == 2 && Path.GetExtension(dialog.FileName).ToLowerInvariant() is not (".jpg" or ".jpeg") ? Path.ChangeExtension(dialog.FileName, ".jpg") : dialog.FileName);
    }

    private string? SaveToFolder() => Write(() =>
    {
        var folder = ScreenshotService.Folder(_settings);
        return Path.Combine(folder, ShotFiles.Name(DateTime.Now, name => File.Exists(Path.Combine(folder, name))));
    });

    private string? Write(Func<string> choose)
    {
        try
        {
            var path = choose();
            ShotRenderer.Save(Finished(), path);
            _unsaved = false;
            Say("Kaydedildi: " + path);
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Error("Ekran görüntüsü kaydedilemedi", e);
            Say("Kaydedilemedi: " + e.Message);
            return null;
        }
    }

    private void OnMail(object sender, RoutedEventArgs e)
    {
        if (SaveToFolder() is not { } path) return;
        try
        {
            Process.Start(new ProcessStartInfo("outlook.exe") { UseShellExecute = true, ArgumentList = { "/a", path } })?.Dispose();
            Say("Outlook'ta yeni e-posta açılıyor · " + path);
        }
        catch (Win32Exception)
        {
            Say("Klasik Outlook bulunamadı. Görüntü kaydedildi: " + path);
        }
    }

    private void OnPrint(object sender, RoutedEventArgs e)
    {
        var image = Finished();
        try
        {
            var dialog = new PrintDialog();
            if (image.PixelWidth > image.PixelHeight) dialog.PrintTicket.PageOrientation = PageOrientation.Landscape;
            if (dialog.ShowDialog() != true) return;
            const double margin = 40;
            var scale = Math.Min(1, Math.Min((dialog.PrintableAreaWidth - 2 * margin) / image.PixelWidth, (dialog.PrintableAreaHeight - 2 * margin) / image.PixelHeight));
            var page = new DrawingVisual();
            using (var dc = page.RenderOpen()) dc.DrawImage(image, new Rect(margin, margin, image.PixelWidth * scale, image.PixelHeight * scale));
            dialog.PrintVisual(page, _name);
            Say("Yazıcıya gönderildi");
        }
        catch (Exception ex) when (ex is PrintSystemException or InvalidOperationException or Win32Exception)
        {
            Log.Error("Yazdırılamadı", ex);
            Say("Yazdırılamadı: " + ex.Message);
        }
    }

    private BitmapSource Finished()
    {
        FinishText();
        return _renderer.Flatten(_shot);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (TextEntry.IsKeyboardFocused) return; // Harfler araç değiştirmesin, Ctrl+Z yazıyı geri alsın.
        var (ctrl, shift) = (Keyboard.Modifiers.HasFlag(ModifierKeys.Control), Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        Action? run = (e.Key, ctrl, shift) switch
        {
            (Key.Z, true, false) => () => OnUndo(this, e),
            (Key.Y, true, _) or (Key.Z, true, true) => _shot.Redo,
            (Key.C, true, _) => () => OnCopy(this, e),
            (Key.S, true, true) => () => OnSaveAs(this, e),
            (Key.S, true, false) => () => SaveToFolder(),
            (Key.P, true, _) => () => OnPrint(this, e),
            (Key.D0 or Key.NumPad0, true, _) => () =>
            {
                _fit = true;
                Fit();
            },
            (Key.Delete, _, _) => () => OnDelete(this, e),
            (Key.Escape, _, _) => () =>
            {
                if (Canvas.CancelDrawing()) return;
                if (Canvas.Selected is not null) Canvas.Selected = null;
                else Close();
            },
            _ => null,
        };
        if (run is null && Keyboard.Modifiers == ModifierKeys.None && AllTools.FirstOrDefault(t => t.Key == e.Key) is { Name: not null } tool) run = () => Pick(tool.Tool);
        if (run is null) return;
        e.Handled = true;
        run();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        FinishText();
        if (_unsaved && !IsSessionEnding
            && MessageBox.Show(this, "İşaretler kopyalanmadı ya da kaydedilmedi. Yine de kapatılsın mı?", "Ekran görüntüsü", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            e.Cancel = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _save(); // Renk ve kalınlık.
    }
}
