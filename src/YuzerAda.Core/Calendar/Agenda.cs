using YuzerAda.Core.Display;

namespace YuzerAda.Core.Calendar;

/// <summary>Outlook takvimindeki bir randevu; saatler yereldir. Recurring: yinelenen dizinin bir günü.</summary>
public sealed record Meeting(string Id, string Subject, DateTime Start, DateTime End, string Location, bool AllDay, bool Recurring)
{
    public string Title => string.IsNullOrWhiteSpace(Subject) ? "(Konusuz)" : Subject.Trim();
}

/// <summary>Randevuların sırası ve zaman yazıları.</summary>
public static class Agenda
{
    /// <summary>Bitmemiş olanlar, başlangıcına göre.</summary>
    public static IReadOnlyList<Meeting> Upcoming(IEnumerable<Meeting> meetings, DateTime now) =>
        [.. meetings.Where(m => m.End > now || (m.Start == m.End && m.Start >= now)).DistinctBy(m => (m.Title, m.Start, m.End)).OrderBy(m => m.Start).ThenBy(m => m.End)];

    /// <summary>Saati belli, henüz başlamamış ilk randevu.</summary>
    public static Meeting? Next(IEnumerable<Meeting> meetings, DateTime now) => Upcoming(meetings, now).FirstOrDefault(m => !m.AllDay && m.Start > now);

    public static string When(Meeting m, DateTime now)
    {
        if (m.AllDay) return m.Start.Date <= now.Date ? "tüm gün" : $"{DayName(m.Start, now)} · tüm gün";
        if (m.Start <= now) return $"sürüyor · {Span(m.End - now)} kaldı";
        if (m.Start - now < TimeSpan.FromMinutes(1)) return "şimdi";
        return m.Start.Date == now.Date ? $"{Span(m.Start - now)} sonra" : $"{DayName(m.Start, now)} {Clock(m.Start)}";
    }

    /// <summary>Widget'taki günler; dün başlayıp süren randevu bugünün altındadır.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<Meeting> Meetings)> Days(IEnumerable<Meeting> meetings, DateTime now) =>
        [.. Upcoming(meetings, now).GroupBy(m => m.Start.Date < now.Date ? now.Date : m.Start.Date)
            .Select(g => (Capital(DayName(g.Key, now)), (IReadOnlyList<Meeting>)[.. g]))];

    /// <summary>Dar adadaki geri sayım ("8 dk"); hatırlatma süresine girilmediyse boş.</summary>
    public static string Badge(IEnumerable<Meeting> meetings, DateTime now, int leadMinutes) =>
        Next(meetings, now) is { } next && next.Start - now <= TimeSpan.FromMinutes(leadMinutes) ? Span(next.Start - now) : "";

    public static string Clock(DateTime at) => at.ToString("HH:mm", Format.Turkish);

    /// <summary>Yukarı yuvarlar: 11 dk 20 sn "12 dk"dır.</summary>
    internal static string Span(TimeSpan t)
    {
        var minutes = (int)Math.Ceiling(t.TotalMinutes);
        return minutes < 60 ? $"{minutes} dk" : minutes % 60 == 0 ? $"{minutes / 60} sa" : $"{minutes / 60} sa {minutes % 60} dk";
    }

    private static string DayName(DateTime day, DateTime now) => (day.Date - now.Date).Days switch
    {
        0 => "bugün",
        1 => "yarın",
        _ => day.ToString("d MMMM dddd", Format.Turkish),
    };

    private static string Capital(string s) => char.ToUpper(s[0], Format.Turkish) + s[1..];
}

/// <summary>Her randevuyu bir kez başlamadan önce, bir kez de başlarken hatırlatır.</summary>
public sealed class MeetingReminder
{
    private static readonly TimeSpan StartWindow = TimeSpan.FromMinutes(2);
    private readonly HashSet<(string Id, DateTime Start, bool AtStart)> _told = [];

    /// <param name="hiddenSince">Ada tam ekran yüzünden gizliydiyse gizlendiği an: o sırada başlayan ve süren randevu da söylenir.</param>
    public IReadOnlyList<(Meeting Meeting, string Title, string Text)> Due(IEnumerable<Meeting> meetings, DateTime now, int leadMinutes, DateTime? hiddenSince = null)
    {
        if (leadMinutes <= 0) return [];
        List<(Meeting, string, string)> due = [];
        foreach (var m in meetings.Where(m => !m.AllDay && (m.End > now || m.Start == m.End))
            .DistinctBy(m => (m.Title, m.Start, m.End)).OrderBy(m => m.Start).ThenBy(m => m.End))
        {
            var left = m.Start - now;
            var atStart = left <= TimeSpan.Zero;
            if (atStart ? -left >= StartWindow && !(m.Start >= hiddenSince && m.End > now) : left > TimeSpan.FromMinutes(leadMinutes)) continue;
            if (!_told.Add((m.Id, m.Start, atStart))) continue;
            var place = string.IsNullOrWhiteSpace(m.Location) ? "" : $" · {m.Location.Trim()}";
            due.Add((m, m.Title, $"{(-left >= StartWindow ? Agenda.Span(-left) + " önce başladı" : atStart ? "şimdi başlıyor" : Agenda.Span(left) + " sonra")} · {Agenda.Clock(m.Start)}{place}"));
        }
        _told.RemoveWhere(t => t.Start < now.AddDays(-1));
        return due;
    }
}
