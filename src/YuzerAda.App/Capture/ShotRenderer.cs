using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YuzerAda.App.Themes;
using YuzerAda.Core.Capture;
using YuzerAda.Core.Layout;
using YuzerAda.Core.Look;

namespace YuzerAda.App.Capture;

/// <summary>Görüntüyü ve işaretleri çizer; ekrandaki ile kaydedilen aynı koddan çıkar. Birim, görüntünün pikselidir.</summary>
internal sealed class ShotRenderer(BitmapSource image)
{
    private static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private readonly Dictionary<Box, BitmapSource> _blurred = [];

    public BitmapSource Image => image;

    public void Draw(DrawingContext dc, IEnumerable<ShotMark> marks)
    {
        dc.DrawImage(image, new Rect(0, 0, image.PixelWidth, image.PixelHeight));
        foreach (var mark in marks) Draw(dc, mark, isDraft: false);
    }

    /// <param name="isDraft">Sürüklenirken: gizleme alanı her harekette hesaplanmaz, yalnızca yeri gösterilir.</param>
    public void Draw(DrawingContext dc, ShotMark mark, bool isDraft)
    {
        var rgb = Rgb.Parse(mark.Color) ?? Rgb.Black;
        var brush = ThemeManager.Brush(rgb);
        var pen = new Pen(brush, mark.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var b = ShotMath.Bounds(mark);
        var rect = new Rect(b.X, b.Y, b.Width, b.Height);
        switch (mark.Tool)
        {
            case ShotTool.Rectangle: dc.DrawRoundedRectangle(null, pen, rect, 2, 2); break;
            case ShotTool.Ellipse: dc.DrawEllipse(null, pen, new Point(b.CenterX, b.CenterY), b.Width / 2, b.Height / 2); break;
            case ShotTool.Line: dc.DrawLine(pen, P(mark.Points[0]), P(mark.Points[^1])); break;
            case ShotTool.Arrow:
                var head = ShotMath.ArrowHead(mark.Points[0], mark.Points[^1], mark.Width);
                // Gövde ucun içinde biter; kalın çizgi okun sivri ucundan taşmasın.
                dc.DrawLine(pen, P(mark.Points[0]), new Point((head[1].X + head[2].X) / 2, (head[1].Y + head[2].Y) / 2));
                dc.DrawGeometry(brush, null, Path(head, closed: true));
                break;
            case ShotTool.Pen when mark.Points.Count == 1: dc.DrawEllipse(brush, null, P(mark.Points[0]), mark.Width / 2, mark.Width / 2); break;
            case ShotTool.Pen: dc.DrawGeometry(null, pen, Path(mark.Points, closed: false)); break;
            case ShotTool.Highlight: dc.DrawRectangle(ThemeManager.Brush(rgb, 0x59), null, rect); break;
            case ShotTool.Text:
                var text = Text(mark.Text, ShotMath.FontSize(mark.Width), brush).BuildGeometry(P(mark.Points[0]));
                // Karşıt renkte ince kenar: yazı her zeminde okunur.
                dc.DrawGeometry(null, new Pen(ThemeManager.Brush(rgb.TextColor), ShotMath.FontSize(mark.Width) / 6) { LineJoin = PenLineJoin.Round }, text);
                dc.DrawGeometry(brush, null, text);
                break;
            case ShotTool.Number:
                var r = ShotMath.NumberRadius(mark.Width);
                var number = Text(mark.Number.ToString(CultureInfo.InvariantCulture), r * 1.15, ThemeManager.Brush(rgb.TextColor));
                dc.DrawEllipse(brush, new Pen(ThemeManager.Brush(rgb.TextColor), Math.Max(1.5, r / 9)), P(mark.Points[0]), r, r);
                dc.DrawText(number, new Point(mark.Points[0].X - number.Width / 2, mark.Points[0].Y - number.Height / 2));
                break;
            case ShotTool.Blur when isDraft: dc.DrawRectangle(ThemeManager.Brush(new Rgb(128, 128, 128), 0xCC), null, rect); break;
            case ShotTool.Blur:
                var area = ShotMath.Pixels(ShotMath.Intersect(b, new Box(0, 0, image.PixelWidth, image.PixelHeight)));
                if (area is { Width: >= 1, Height: >= 1 }) dc.DrawImage(Blurred(area), new Rect(area.X, area.Y, area.Width, area.Height));
                break;
        }
    }

    /// <summary>Yazının kapladığı alan; köşesi <paramref name="at"/> noktasındadır.</summary>
    public static Dot Corner(Dot at, string text, double width)
    {
        var size = Text(text, ShotMath.FontSize(width), Brushes.Black);
        return new Dot(at.X + Math.Max(size.Width, 1), at.Y + Math.Max(size.Height, 1));
    }

    /// <summary>İşaretler işlenmiş, kırpılmış son görüntü.</summary>
    public BitmapSource Flatten(ShotDocument shot)
    {
        var crop = shot.Crop;
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(-crop.X, -crop.Y));
            Draw(dc, shot.Marks);
        }
        var target = new RenderTargetBitmap((int)crop.Width, (int)crop.Height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        // Saydamlık kanalı olmayan biçim: bazı programlar panodaki saydam resmi siyah gösterir.
        var flat = new FormatConvertedBitmap(target, PixelFormats.Bgr32, null, 0);
        flat.Freeze();
        return flat;
    }

    public static void Save(BitmapSource image, string path)
    {
        BitmapEncoder encoder = System.IO.Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" ? new JpegBitmapEncoder { QualityLevel = 92 } : new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private BitmapSource Blurred(Box area)
    {
        if (_blurred.TryGetValue(area, out var ready)) return ready;
        int width = (int)area.Width, height = (int)area.Height;
        var part = new FormatConvertedBitmap(new CroppedBitmap(image, new Int32Rect((int)area.X, (int)area.Y, width, height)), PixelFormats.Bgr32, null, 0);
        var pixels = new byte[width * height * 4];
        part.CopyPixels(pixels, width * 4, 0);
        ShotMath.Pixelate(pixels, width, height);
        var blurred = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
        blurred.Freeze();
        return _blurred[area] = blurred;
    }

    private static FormattedText Text(string text, double size, Brush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Face, size, brush, 1);

    private static StreamGeometry Path(IReadOnlyList<Dot> points, bool closed)
    {
        var path = new StreamGeometry();
        using (var g = path.Open())
        {
            g.BeginFigure(P(points[0]), closed, closed);
            g.PolyLineTo([.. points.Skip(1).Select(P)], true, true);
        }
        path.Freeze();
        return path;
    }

    private static Point P(Dot d) => new(d.X, d.Y);
}
