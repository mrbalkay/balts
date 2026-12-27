namespace YuzerAda.Core.Display;

/// <summary>Pazartesiyle başlayan 6x7 ay ızgarası; ay dışındaki hücreler null.</summary>
public static class MonthGrid
{
    public static IReadOnlyList<int?> For(DateOnly date)
    {
        var first = new DateOnly(date.Year, date.Month, 1);
        var offset = ((int)first.DayOfWeek + 6) % 7;
        var count = DateTime.DaysInMonth(date.Year, date.Month);
        return [.. Enumerable.Range(0, 42).Select(i => i >= offset && i < offset + count ? i - offset + 1 : (int?)null)];
    }
}
