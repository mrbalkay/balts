using System.Globalization;

namespace YuzerAda.Core.Look;

/// <summary>Kullanıcının seçtiği renk ve üstündeki yazının okunması için gereken hesaplar.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>Simge ve kısa yazılar için en az karşıtlık (WCAG).</summary>
    public const double MinContrast = 3;

    public static readonly Rgb Black = new(0, 0, 0);
    public static readonly Rgb White = new(255, 255, 255);

    /// <summary>"#RRGGBB" veya "#RGB"; baştaki # yazılmayabilir. Renk değilse null.</summary>
    public static Rgb? Parse(string? text)
    {
        var hex = (text ?? "").Trim().TrimStart('#');
        if (!hex.All(char.IsAsciiHexDigit)) return null;
        if (hex.Length == 3) hex = string.Concat(hex.Select(c => new string(c, 2)));
        if (hex.Length != 6) return null;
        var value = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    private double Luminance
    {
        get
        {
            return 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);
            static double Linear(byte c) => c / 255.0 is var v && v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
    }

    public double Contrast(Rgb other)
    {
        var (a, b) = (Luminance, other.Luminance);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>Bu zeminde daha iyi okunan yazı rengi: siyah ya da beyaz.</summary>
    public Rgb TextColor => Contrast(White) >= Contrast(Black) ? White : Black;

    public bool IsLight => TextColor == Black;

    public Rgb Mix(Rgb other, double amount)
    {
        return new Rgb(Part(R, other.R), Part(G, other.G), Part(B, other.B));
        byte Part(byte from, byte to) => (byte)Math.Round(from + (to - from) * amount);
    }

    /// <summary>Ton 0-360, doygunluk ve parlaklık 0-1.</summary>
    public (double H, double S, double V) ToHsv()
    {
        double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B)), range = max - min;
        var hue = range == 0 ? 0 : max == R ? (G - B) / range : max == G ? 2 + (B - R) / range : 4 + (R - G) / range;
        return ((hue < 0 ? hue + 6 : hue) * 60, max == 0 ? 0 : range / max, max / 255);
    }

    public static Rgb FromHsv(double h, double s, double v)
    {
        return new Rgb(Part(5), Part(3), Part(1));
        byte Part(int n)
        {
            var k = (n + h / 60) % 6;
            return (byte)Math.Round(255 * (v - v * s * Math.Clamp(Math.Min(k, 4 - k), 0, 1)));
        }
    }

    /// <summary>Zeminde seçilmiyorsa okunana kadar açılır ya da koyulur.</summary>
    public Rgb ReadableOn(Rgb back)
    {
        for (var amount = 0.0; amount < 1; amount += 0.1)
        {
            if (Mix(back.TextColor, amount) is var color && color.Contrast(back) >= MinContrast) return color;
        }
        return back.TextColor;
    }
}
