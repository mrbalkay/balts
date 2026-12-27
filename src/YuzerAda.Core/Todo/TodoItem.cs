using YuzerAda.Core.Display;

namespace YuzerAda.Core.Todo;

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public DateTime? Due { get; set; }
    public bool HasTime { get; set; }
    public bool Done { get; set; }
    public bool Reminded { get; set; }
}

public static class TodoRules
{
    /// <summary>Zamanı gelen saatli işleri döndürür ve hatırlatıldı olarak işaretler.</summary>
    public static IReadOnlyList<TodoItem> TakeDue(IEnumerable<TodoItem> items, DateTime now)
    {
        var due = items.Where(i => i is { Done: false, Reminded: false, HasTime: true } && i.Due <= now).ToList();
        foreach (var item in due) item.Reminded = true;
        return due;
    }

    public static IReadOnlyList<TodoItem> Sort(IEnumerable<TodoItem> items) =>
        [.. items.OrderBy(i => i.Done).ThenBy(i => i.Due ?? DateTime.MaxValue)];

    public static bool IsOverdue(TodoItem item, DateTime now) =>
        !item.Done && item.Due is { } due && (item.HasTime ? due < now : due.Date < now.Date);

    public static string DueText(TodoItem item, DateTime now)
    {
        if (item.Due is not { } due) return "";
        var day = (due.Date - now.Date).Days switch
        {
            0 => "bugün",
            1 => "yarın",
            -1 => "dün",
            _ => due.ToString("d MMM ddd", Format.Turkish),
        };
        return item.HasTime ? $"{day} {due:HH:mm}" : day;
    }
}
