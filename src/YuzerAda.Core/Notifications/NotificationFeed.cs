namespace YuzerAda.Core.Notifications;

/// <summary>Yoklama sonuçlarından yeni bildirimleri ayırır; ilk okuma başlangıç noktasıdır.</summary>
public sealed class NotificationFeed
{
    private HashSet<uint>? _seen;

    public bool HasBaseline => _seen is not null;

    public IReadOnlyList<uint> TakeNew(IReadOnlyList<uint> current)
    {
        var previous = _seen;
        _seen = [.. current];
        return previous is null ? [] : [.. current.Where(id => !previous.Contains(id))];
    }

    public void Reset() => _seen = null;
}
