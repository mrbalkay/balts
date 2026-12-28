using System.Globalization;

namespace YuzerAda.Core.Island;

/// <summary>Bir günde biten Pomodoro turları.</summary>
public sealed class FocusDay
{
    public int Rounds { get; set; }
    public int Minutes { get; set; }
}

/// <summary>Pomodoro istatistiği: "2026-12-28" → o günün turları.</summary>
public static class FocusLog
{
    private const int KeptDays = 400;

    public static void Record(Dictionary<string, FocusDay> log, DateTime now, TimeSpan work)
    {
        var key = Key(now);
        if (!log.TryGetValue(key, out var day)) log[key] = day = new FocusDay();
        day.Rounds++;
        day.Minutes += (int)Math.Round(work.TotalMinutes);
        var oldest = Key(now.AddDays(-KeptDays));
        foreach (var old in log.Keys.Where(k => string.CompareOrdinal(k, oldest) < 0).ToList()) log.Remove(old);
    }

    public static FocusDay On(IReadOnlyDictionary<string, FocusDay> log, DateTime day) => log.TryGetValue(Key(day), out var found) ? found : new FocusDay();

    /// <summary>Bugünün haftası, pazartesiden pazara.</summary>
    public static IReadOnlyList<(DateTime Date, FocusDay Day)> Week(IReadOnlyDictionary<string, FocusDay> log, DateTime now)
    {
        var monday = now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
        return [.. Enumerable.Range(0, 7).Select(i => (monday.AddDays(i), On(log, monday.AddDays(i))))];
    }

    /// <summary>"Bugün 3 tur · 1 sa 15 dk"</summary>
    public static string Text(string name, int rounds, int minutes) => rounds == 0 ? $"{name} henüz tur yok" : $"{name} {rounds} tur · {Duration(minutes)}";

    private static string Duration(int minutes) => minutes < 60 ? $"{minutes} dk" : minutes % 60 == 0 ? $"{minutes / 60} sa" : $"{minutes / 60} sa {minutes % 60} dk";

    internal static Dictionary<string, FocusDay> Clean(Dictionary<string, FocusDay>? log) => (log ?? [])
        .Where(p => p.Value is { Rounds: > 0, Minutes: >= 0 } && DateTime.TryParseExact(p.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        .ToDictionary(p => p.Key, p => p.Value);

    private static string Key(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
