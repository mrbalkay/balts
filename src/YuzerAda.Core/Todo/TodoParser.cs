using System.Text.RegularExpressions;
using YuzerAda.Core.Display;

namespace YuzerAda.Core.Todo;

/// <summary>"yarın 14:30 toplantı" gibi yazılardan zamanı ayırır. Anlaşılmayan yazı olduğu gibi kalır.</summary>
public static partial class TodoParser
{
    private const string Suffix = @"(?:['’]?[dt][ae])?(?!\w)";

    [GeneratedRegex(@"(?<!\w)(?:(?<h>\d{1,3})(?<half>\s+buçuk)?\s*(?:saat|sa)(?:\s+(?<m>\d{1,3})\s*(?:dk|dakika))?|(?<m>\d{1,3})\s*(?:dk|dakika)|(?<half>yarım)\s+saat)\s+sonra(?!\w)")]
    private static partial Regex Relative();

    [GeneratedRegex(@"(?<!\w)(?:(?:bu\s+)?(?<p>sabah|öğlen|öğleden\s+sonra|akşam|gece)\s+(?:saat\s+)?(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?|saat\s+(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?|(?<h>\d{1,2}):(?<m>\d{2}))" + Suffix)]
    private static partial Regex Clock();

    [GeneratedRegex(@"(?<!\w)(?:(?<rel>bugün|yarın|öbür\s+gün)|(?<n>\d{1,3})\s+gün\s+sonra|(?:(?<next>haftaya)\s+)?(?<w>pazartesi|salı|çarşamba|perşembe|cuma|cumartesi|pazar)(?:\s+günü)?|(?<next>haftaya)|(?<d>\d{1,2})\s+(?<mo>ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık)(?:\s+(?<y>20\d{2}))?)(?!\w)")]
    private static partial Regex Day();

    private static readonly string[] Weekdays = ["pazar", "pazartesi", "salı", "çarşamba", "perşembe", "cuma", "cumartesi"];
    private static readonly string[] Months =
        ["ocak", "şubat", "mart", "nisan", "mayıs", "haziran", "temmuz", "ağustos", "eylül", "ekim", "kasım", "aralık"];

    public static TodoItem Parse(string input, DateTime now)
    {
        var text = input.Trim();
        // Türkçe küçük harf uzunluğu değiştirmez; konumlar özgün yazıyla aynıdır.
        var lower = text.ToLower(Format.Turkish);

        if (Relative().Match(lower) is { Success: true } r)
            return Item(text, [r], now.AddMinutes(Number(r, "h") * 60 + Number(r, "m") + (r.Groups["half"].Success ? 30 : 0)), true);

        List<Match> used = [];
        DateTime? date = null;
        if (Day().Match(lower) is { Success: true } d && ToDate(d, now) is { } parsed)
        {
            date = parsed;
            used.Add(d);
        }

        if (Clock().Match(lower) is { Success: true } c)
        {
            var (hour, minute) = (Number(c, "h"), Number(c, "m"));
            if (hour < 24 && minute < 60)
            {
                used.Add(c);
                var day = date ?? now.Date;
                var due = day.AddMinutes(hour * 60 + minute);
                if (IsAfternoon(c.Groups["p"].Value, hour)) due = due.AddHours(12);
                // "bugün saat 5'te" öğleden sonra yazıldıysa 17:00 demektir.
                else if (!c.Groups["p"].Success && !c.Groups["m"].Success && hour is > 0 and < 12 && day == now.Date &&
                    due <= now && due.AddHours(12) > now) due = due.AddHours(12);
                if (date is null && due <= now) due = due.AddDays(1);
                return Item(text, used, due, true);
            }
        }
        return Item(text, used, date, false);
    }

    private static bool IsAfternoon(string period, int hour) =>
        period == "gece" ? hour is >= 8 and <= 12
        : (period == "akşam" || period.StartsWith("öğle", StringComparison.Ordinal)) && hour is > 0 and < 12 && !(period == "öğlen" && hour >= 10);

    private static int Number(Match m, string group) => m.Groups[group].Success ? int.Parse(m.Groups[group].Value) : 0;

    private static DateTime? ToDate(Match m, DateTime now)
    {
        if (m.Groups["rel"].Success)
            return now.Date.AddDays(m.Groups["rel"].Value switch { "bugün" => 0, "yarın" => 1, _ => 2 });

        if (m.Groups["n"].Success) return now.Date.AddDays(Number(m, "n"));

        if (m.Groups["w"].Success)
        {
            if (m.Groups["next"].Success)
            {
                var monday = now.Date.AddDays(7 - ((int)now.DayOfWeek + 6) % 7);
                return monday.AddDays((Array.IndexOf(Weekdays, m.Groups["w"].Value) + 6) % 7);
            }
            var ahead = (Array.IndexOf(Weekdays, m.Groups["w"].Value) - (int)now.DayOfWeek + 7) % 7;
            return now.Date.AddDays(ahead == 0 ? 7 : ahead);
        }

        if (m.Groups["next"].Success) return now.Date.AddDays(7);

        var (day, month) = (int.Parse(m.Groups["d"].Value), Array.IndexOf(Months, m.Groups["mo"].Value) + 1);
        foreach (var year in m.Groups["y"].Success ? [Number(m, "y")] : (int[])[now.Year, now.Year + 1])
        {
            if (day < 1 || day > DateTime.DaysInMonth(year, month)) continue;
            var date = new DateTime(year, month, day, 0, 0, 0, now.Kind);
            if (date >= now.Date || m.Groups["y"].Success) return date;
        }
        return null;
    }

    private static TodoItem Item(string text, List<Match> used, DateTime? due, bool hasTime)
    {
        var rest = text;
        foreach (var m in used.OrderByDescending(m => m.Index)) rest = rest.Remove(m.Index, m.Length);
        rest = string.Join(' ', rest.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim(',', '-', ' ');
        return new TodoItem { Text = rest.Length == 0 ? text : rest, Due = due, HasTime = hasTime };
    }
}
