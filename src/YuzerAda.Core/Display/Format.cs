using System.Globalization;

namespace YuzerAda.Core.Display;

public static class Format
{
    public static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Yukarı yuvarlar; 5 dakikalık zamanlayıcı 05:00 ile başlar.</summary>
    public static string Countdown(TimeSpan left)
    {
        var t = TimeSpan.FromSeconds(Math.Ceiling(left.TotalSeconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t:mm\\:ss}" : t.ToString("mm\\:ss");
    }

    public static string Uptime(TimeSpan up) =>
        up.TotalDays >= 1 ? $"{(int)up.TotalDays} gün {up.Hours} sa"
        : up.TotalHours >= 1 ? $"{up.Hours} sa {up.Minutes} dk"
        : $"{up.Minutes} dk";

    /// <summary>Şarkı konumu.</summary>
    public static string Track(TimeSpan position)
    {
        if (position < TimeSpan.Zero) position = TimeSpan.Zero;
        return position.TotalHours >= 1 ? $"{(int)position.TotalHours}:{position:mm\\:ss}" : position.ToString("m\\:ss");
    }

    public static string Speed(double bytesPerSecond)
    {
        var kb = Math.Max(0, bytesPerSecond) / 1024;
        return kb < 1000
            ? string.Create(Turkish, $"{kb:0} KB/sn")
            : string.Create(Turkish, $"{kb / 1024:0.0} MB/sn");
    }

    /// <summary>Kabarcığa sığan kalan süre: dakika, son dakikada saniye.</summary>
    public static string Bubble(TimeSpan left) => left.TotalSeconds <= 59 ? $"{Math.Max(0, Math.Ceiling(left.TotalSeconds)):0}s"
        : left.TotalMinutes < 100 ? $"{Math.Ceiling(left.TotalMinutes):0}" : $"{Math.Ceiling(left.TotalHours):0}sa";
}
