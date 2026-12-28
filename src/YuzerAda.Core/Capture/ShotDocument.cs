using YuzerAda.Core.Layout;

namespace YuzerAda.Core.Capture;

public enum ShotTool { Select, Rectangle, Ellipse, Line, Arrow, Pen, Highlight, Text, Number, Blur, Crop }

/// <summary>Görüntünün kendi pikselleriyle bir nokta.</summary>
public readonly record struct Dot(double X, double Y);

/// <summary>
/// Görüntünün üstüne konan tek işaret. Points: kutu ve çizgilerde iki uç, kalemde yol, yazıda sol üst ve sağ alt köşe,
/// numarada merkez. Color "#RRGGBB" biçimindedir.
/// </summary>
public sealed record ShotMark(ShotTool Tool, IReadOnlyList<Dot> Points, string Color, double Width, string Text = "", int Number = 0);

/// <summary>Ekran görüntüsünün işaretleri ve kırpması. Görüntünün kendisi hiç değişmez; her adım geri alınabilir.</summary>
public sealed class ShotDocument(double width, double height)
{
    private sealed record State(IReadOnlyList<ShotMark> Marks, Box Crop);

    private readonly Stack<State> _undo = [], _redo = [];
    private State _now = new([], new Box(0, 0, width, height));

    public IReadOnlyList<ShotMark> Marks => _now.Marks;

    public Box Crop => _now.Crop;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public int NextNumber => Marks.Where(m => m.Tool == ShotTool.Number).Select(m => m.Number).DefaultIfEmpty(0).Max() + 1;

    public event Action? Changed;

    public void Add(ShotMark mark) => Set(_now with { Marks = [.. Marks, mark] });

    public void Remove(ShotMark mark) => Set(_now with { Marks = [.. Marks.Where(m => !ReferenceEquals(m, mark))] });

    /// <param name="continues">Süren bir değişikliğin (kalınlık çubuğunu sürüklemek) devamı: geri alınınca hepsi birden geri alınır.</param>
    public void Replace(ShotMark old, ShotMark mark, bool continues = false)
    {
        var next = _now with { Marks = [.. Marks.Select(m => ReferenceEquals(m, old) ? mark : m)] };
        if (!continues || _undo.Count == 0)
        {
            Set(next);
            return;
        }
        _redo.Clear();
        _now = next;
        Changed?.Invoke();
    }

    /// <summary>Görüntünün dışına taşan kısım atılır; tıklama sayılacak kadar küçükse kırpılmaz.</summary>
    public bool SetCrop(Box area)
    {
        var cut = ShotMath.Pixels(ShotMath.Intersect(area, new Box(0, 0, width, height)));
        if (cut.Width < 4 || cut.Height < 4) return false;
        Set(_now with { Crop = cut });
        return true;
    }

    public void Undo() => Step(_undo, _redo);

    public void Redo() => Step(_redo, _undo);

    /// <summary>Noktanın altındaki en üstteki işaret.</summary>
    public ShotMark? At(Dot p, double tolerance) => Marks.LastOrDefault(m => ShotMath.Hits(m, p, tolerance));

    private void Set(State next)
    {
        _undo.Push(_now);
        _redo.Clear();
        _now = next;
        Changed?.Invoke();
    }

    private void Step(Stack<State> from, Stack<State> to)
    {
        if (from.Count == 0) return;
        to.Push(_now);
        _now = from.Pop();
        Changed?.Invoke();
    }
}

public static class ShotMath
{
    public static Box Between(Dot a, Dot b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    /// <summary>Kesişmiyorlarsa boyutu sıfırdır.</summary>
    public static Box Intersect(Box a, Box b)
    {
        double x = Math.Max(a.X, b.X), y = Math.Max(a.Y, b.Y);
        return new Box(x, y, Math.Max(0, Math.Min(a.Right, b.Right) - x), Math.Max(0, Math.Min(a.Bottom, b.Bottom) - y));
    }

    /// <summary>Tam piksele oturtur.</summary>
    public static Box Pixels(Box b)
    {
        double x = Math.Round(b.X), y = Math.Round(b.Y);
        return new Box(x, y, Math.Round(b.Right) - x, Math.Round(b.Bottom) - y);
    }

    /// <summary>Shift basılıyken: kutu ve daire kareye, çizgi ve ok 45 derecelik adımlara oturur.</summary>
    public static Dot Constrain(ShotTool tool, Dot from, Dot to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y;
        if (tool is ShotTool.Line or ShotTool.Arrow)
        {
            var angle = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
            var length = Math.Sqrt(dx * dx + dy * dy);
            return new Dot(from.X + length * Math.Cos(angle), from.Y + length * Math.Sin(angle));
        }
        var side = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return new Dot(from.X + (dx < 0 ? -side : side), from.Y + (dy < 0 ? -side : side));
    }

    /// <summary>Ok ucunun üç köşesi; ilki ucun kendisidir. Kısa okta uç, okun boyunu aşmaz.</summary>
    public static IReadOnlyList<Dot> ArrowHead(Dot from, Dot to, double width)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.01) return [to, to, to];
        var size = Math.Min(length, 8 + width * 3);
        double ux = dx / length, uy = dy / length, bx = to.X - ux * size, by = to.Y - uy * size, half = size * 0.45;
        return [to, new Dot(bx - uy * half, by + ux * half), new Dot(bx + uy * half, by - ux * half)];
    }

    public static double NumberRadius(double width) => 11 + width * 2;

    public static double FontSize(double width) => 12 + width * 3;

    public static ShotMark Move(ShotMark mark, double dx, double dy) => mark with { Points = [.. mark.Points.Select(p => new Dot(p.X + dx, p.Y + dy))] };

    public static Box Bounds(ShotMark mark)
    {
        if (mark.Tool == ShotTool.Number)
        {
            var r = NumberRadius(mark.Width);
            return new Box(mark.Points[0].X - r, mark.Points[0].Y - r, 2 * r, 2 * r);
        }
        return Between(new Dot(mark.Points.Min(p => p.X), mark.Points.Min(p => p.Y)), new Dot(mark.Points.Max(p => p.X), mark.Points.Max(p => p.Y)));
    }

    internal static bool Hits(ShotMark mark, Dot p, double tolerance)
    {
        var reach = tolerance + mark.Width / 2;
        if (mark.Tool is ShotTool.Line or ShotTool.Arrow or ShotTool.Pen)
            return mark.Points.Count == 1
                ? Distance(p, mark.Points[0], mark.Points[0]) <= reach
                : mark.Points.Zip(mark.Points.Skip(1)).Any(s => Distance(p, s.First, s.Second) <= reach);
        var b = Bounds(mark);
        var inside = p.X >= b.X - reach && p.X <= b.Right + reach && p.Y >= b.Y - reach && p.Y <= b.Bottom + reach;
        // Boş çerçevenin içi tıklanınca altındaki işaret seçilebilsin.
        return inside && (mark.Tool is not (ShotTool.Rectangle or ShotTool.Ellipse)
            || p.X <= b.X + reach || p.X >= b.Right - reach || p.Y <= b.Y + reach || p.Y >= b.Bottom - reach
            || (mark.Tool == ShotTool.Ellipse && Math.Abs(Radius(b, p) - 1) * Math.Min(b.Width, b.Height) / 2 <= reach));
    }

    /// <summary>Elipsin merkezinde 0, çizgisinde 1.</summary>
    private static double Radius(Box b, Dot p) =>
        b.Width <= 0 || b.Height <= 0 ? 0 : Math.Sqrt(Math.Pow((p.X - b.CenterX) / (b.Width / 2), 2) + Math.Pow((p.Y - b.CenterY) / (b.Height / 2), 2));

    private static double Distance(Dot p, Dot a, Dot b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, length = dx * dx + dy * dy;
        var t = length == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / length, 0, 1);
        double x = p.X - (a.X + t * dx), y = p.Y - (a.Y + t * dy);
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>
    /// Piksel başına dört baytlık alanı iri karelere böler; her kare ortalama renginden biraz saptırılıp boyanır.
    /// Kare bir harften büyüktür; rastgele sapma, bilinen yazıları deneyip ortalamaları karşılaştırmayı da önler.
    /// </summary>
    public static void Pixelate(byte[] pixels, int width, int height)
    {
        var cell = CellSize(width, height);
        for (var top = 0; top < height; top += cell)
        for (var left = 0; left < width; left += cell)
        {
            int right = Math.Min(left + cell, width), bottom = Math.Min(top + cell, height), count = (right - left) * (bottom - top);
            Span<long> sum = [0, 0, 0, 0];
            for (var y = top; y < bottom; y++)
            for (var x = left; x < right; x++)
            for (var c = 0; c < 4; c++) sum[c] += pixels[(y * width + x) * 4 + c];
            var shift = System.Security.Cryptography.RandomNumberGenerator.GetInt32(-Noise, Noise + 1);
            for (var y = top; y < bottom; y++)
            for (var x = left; x < right; x++)
            for (var c = 0; c < 4; c++) pixels[(y * width + x) * 4 + c] = (byte)Math.Clamp(sum[c] / count + shift, 0, 255);
        }
    }

    internal const int Noise = 14;

    /// <summary>Tek satırlık kutuda yarım satır; büyük alanda büyük puntoyu da örtecek kadar.</summary>
    public static int CellSize(int width, int height) => Math.Clamp(Math.Min(width, height) / 2, 20, 64);
}
