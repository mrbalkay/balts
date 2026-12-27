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

    public static string Speed(double bytesPerSecond)
    {
        var kb = Math.Max(0, bytesPerSecond) / 1024;
        return kb < 1000
            ? string.Create(Turkish, $"{kb:0} KB/sn")
            : string.Create(Turkish, $"{kb / 1024:0.0} MB/sn");
    }
}
