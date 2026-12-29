namespace YuzerAda.Core.Layout;

/// <summary>
/// Adanın yeri, çalışma alanının oranı olarak saklanır (x: orta nokta, y: üst kenar); çözünürlük değişince de anlamlı kalır.
/// Ada büyürken ekran dışına taşmaz: kenardaysa içeri, alttaysa yukarı doğru açılır.
/// </summary>
public static class IslandPlacement
{
    public const double Gap = 6;

    /// <summary>Pencerenin adanın üstünde bıraktığı boşluk; gökkuşağının ışığı kesilmesin.</summary>
    public const double HeadRoom = 28;
    private const double SnapDistance = 24;

    public static Box Pill(double x, double y, double width, double height, Box area) => new(
        Limit(area.X + x * area.Width - width / 2, area.X + Gap, area.Right - Gap - width),
        Limit(area.Y + y * area.Height, area.Y + Gap, area.Bottom - Gap - height), width, height);

    /// <summary>Adanın bütün boyutlarını içine alan saydam pencere.</summary>
    public static Box Window(double x, double y, double width, double height, Box area) => new(
        Limit(area.X + x * area.Width - width / 2, area.X, area.Right - width),
        Limit(area.Y + y * area.Height - HeadRoom, area.Y, area.Bottom - height), width, height);

    /// <summary>Bırakılan yeri orana çevirir; üst kenara ve ortaya yakınsa oturtur.</summary>
    public static (double X, double Y) FromDrop(double centerX, double top, Box area) => (
        Math.Abs(centerX - area.CenterX) < SnapDistance ? 0.5 : Math.Clamp((centerX - area.X) / area.Width, 0, 1),
        top - area.Y < SnapDistance ? 0 : Math.Clamp((top - area.Y) / area.Height, 0, 1));

    private static double Limit(double value, double min, double max) => Math.Max(min, Math.Min(value, max));
}
