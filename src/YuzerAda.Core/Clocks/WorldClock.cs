using YuzerAda.Core.Display;

namespace YuzerAda.Core.Clocks;

public sealed record City(string Name, string Zone);

/// <param name="Note">Buraya göre fark ve gün: "+8 sa · yarın".</param>
public sealed record CityTime(string Name, string Time, string Note, bool IsDay);

/// <summary>Dünya saatleri. Yaz saati geçişlerini Windows'un saat dilimi bilgisi uygular.</summary>
public static class WorldClock
{
    public const int Limit = 12;

    // Kiev eski adıyla yazılır: "Europe/Kyiv" 2022'de eklendi, eski Windows 10 tanımayabilir.
    public static IReadOnlyList<City> All { get; } =
    [
        new("Abu Dabi", "Asia/Dubai"), new("Almatı", "Asia/Almaty"), new("Amsterdam", "Europe/Amsterdam"), new("Atina", "Europe/Athens"), new("Bağdat", "Asia/Baghdad"),
        new("Bakü", "Asia/Baku"), new("Bangkok", "Asia/Bangkok"), new("Barselona", "Europe/Madrid"), new("Belgrad", "Europe/Belgrade"), new("Berlin", "Europe/Berlin"),
        new("Brüksel", "Europe/Brussels"), new("Buenos Aires", "America/Argentina/Buenos_Aires"), new("Bükreş", "Europe/Bucharest"), new("Chicago", "America/Chicago"),
        new("Delhi", "Asia/Kolkata"), new("Denver", "America/Denver"), new("Doha", "Asia/Qatar"), new("Dubai", "Asia/Dubai"), new("Dublin", "Europe/Dublin"),
        new("Frankfurt", "Europe/Berlin"), new("Hong Kong", "Asia/Hong_Kong"), new("Honolulu", "Pacific/Honolulu"), new("İstanbul", "Europe/Istanbul"), new("Johannesburg", "Africa/Johannesburg"),
        new("Kahire", "Africa/Cairo"), new("Kiev", "Europe/Kiev"), new("Kopenhag", "Europe/Copenhagen"), new("Kuala Lumpur", "Asia/Kuala_Lumpur"), new("Lagos", "Africa/Lagos"),
        new("Lizbon", "Europe/Lisbon"), new("Londra", "Europe/London"), new("Los Angeles", "America/Los_Angeles"), new("Madrid", "Europe/Madrid"), new("Meksiko", "America/Mexico_City"),
        new("Miami", "America/New_York"), new("Milano", "Europe/Rome"), new("Moskova", "Europe/Moscow"), new("Mumbai", "Asia/Kolkata"), new("Münih", "Europe/Berlin"),
        new("Nairobi", "Africa/Nairobi"), new("New York", "America/New_York"), new("Oslo", "Europe/Oslo"), new("Paris", "Europe/Paris"), new("Pekin", "Asia/Shanghai"),
        new("Prag", "Europe/Prague"), new("Riyad", "Asia/Riyadh"), new("Roma", "Europe/Rome"), new("San Francisco", "America/Los_Angeles"), new("São Paulo", "America/Sao_Paulo"),
        new("Seul", "Asia/Seoul"), new("Singapur", "Asia/Singapore"), new("Sidney", "Australia/Sydney"), new("Sofya", "Europe/Sofia"), new("Stokholm", "Europe/Stockholm"),
        new("Şanghay", "Asia/Shanghai"), new("Taşkent", "Asia/Tashkent"), new("Tahran", "Asia/Tehran"), new("Tiflis", "Asia/Tbilisi"), new("Tokyo", "Asia/Tokyo"),
        new("Toronto", "America/Toronto"), new("Varşova", "Europe/Warsaw"), new("Viyana", "Europe/Vienna"), new("Washington", "America/New_York"), new("Zürih", "Europe/Zurich"),
    ];

    public static IReadOnlyList<string> Defaults { get; } = ["Londra", "New York", "Tokyo"];

    public static City? Find(string name) => All.FirstOrDefault(c => c.Name == name);

    /// <summary>Saat dilimini Windows tanımıyorsa null.</summary>
    public static CityTime? At(City city, DateTimeOffset now, TimeZoneInfo home)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(city.Zone, out var zone)) return null;
        var (there, here) = (TimeZoneInfo.ConvertTime(now, zone), TimeZoneInfo.ConvertTime(now, home));
        var ahead = there.Offset - here.Offset;
        var day = (there.Date - here.Date).Days switch { > 0 => " · yarın", < 0 => " · dün", _ => "" };
        return new(city.Name, there.ToString("HH:mm", Format.Turkish), Ahead(ahead) + day, there.Hour is >= 7 and < 19);
    }

    private static string Ahead(TimeSpan by)
    {
        if (by == TimeSpan.Zero) return "aynı saat";
        var (hours, minutes) = ((int)by.Duration().TotalHours, by.Duration().Minutes);
        var text = minutes == 0 ? $"{hours} sa" : hours == 0 ? $"{minutes} dk" : $"{hours} sa {minutes} dk";
        return (by > TimeSpan.Zero ? "+" : "−") + text;
    }
}
