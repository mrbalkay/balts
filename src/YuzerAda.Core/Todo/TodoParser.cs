using System.Text.RegularExpressions;
using YuzerAda.Core.Display;

namespace YuzerAda.Core.Todo;

/// <summary>"yarın 14:30 toplantı" gibi yazılardan zamanı ayırır. Anlaşılmayan yazı olduğu gibi kalır.</summary>
public static partial class TodoParser
{
    private const string Suffix = @"(?:['’]?[dt][ae])?(?!\w)";

    [GeneratedRegex(@"(?<!\w)(?:(?<n>\d{1,3})\s*(?<u>dk|dakika|saat|sa|gün)|(?<half>yarım)\s+saat)\s+sonra(?!\w)")]
    private static partial Regex Relative();

    [GeneratedRegex(@"(?<!\w)(?:saat\s+(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?|(?<h>\d{1,2}):(?<m>\d{2}))" + Suffix)]
    private static partial Regex Clock();

    [GeneratedRegex(@"(?<!\w)(?:(?<rel>bugün|yarın|öbür\s+gün)|(?<w>pazartesi|salı|çarşamba|perşembe|cuma|cumartesi|pazar)(?:\s+günü)?|(?<d>\d{1,2})\s+(?<mo>ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık))(?!\w)")]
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
        {
            var n = r.Groups["half"].Success ? 30 : int.Parse(r.Groups["n"].Value);
            return r.Groups["half"].Success || r.Groups["u"].Value is "dk" or "dakika"
                ? Item(text, [r], now.AddMinutes(n), true)
                : r.Groups["u"].Value == "gün" ? Item(text, [r], now.Date.AddDays(n), false)
                : Item(text, [r], now.AddHours(n), true);
        }

        List<Match> used = [];
        DateTime? date = null;
        if (Day().Match(lower) is { Success: true } d && ToDate(d, now) is { } parsed)
        {
            date = parsed;
            used.Add(d);
        }

        if (Clock().Match(lower) is { Success: true } c)
        {
            var hour = int.Parse(c.Groups["h"].Value);
            var minute = c.Groups["m"].Success ? int.Parse(c.Groups["m"].Value) : 0;
            if (hour < 24 && minute < 60)
            {
                used.Add(c);
                var due = (date ?? now.Date).AddHours(hour).AddMinutes(minute);
                if (date is null && due <= now) due = due.AddDays(1);
                return Item(text, used, due, true);
            }
        }
        return Item(text, used, date, false);
    }

    private static DateTime? ToDate(Match m, DateTime now)
    {
        if (m.Groups["rel"].Success)
            return now.Date.AddDays(m.Groups["rel"].Value switch { "bugün" => 0, "yarın" => 1, _ => 2 });

        if (m.Groups["w"].Success)
        {
            var ahead = (Array.IndexOf(Weekdays, m.Groups["w"].Value) - (int)now.DayOfWeek + 7) % 7;
            return now.Date.AddDays(ahead == 0 ? 7 : ahead);
        }

        var (day, month) = (int.Parse(m.Groups["d"].Value), Array.IndexOf(Months, m.Groups["mo"].Value) + 1);
        foreach (var year in (int[])[now.Year, now.Year + 1])
        {
            if (day < 1 || day > DateTime.DaysInMonth(year, month)) continue;
            var date = new DateTime(year, month, day, 0, 0, 0, now.Kind);
            if (date >= now.Date) return date;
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
