namespace YuzerAda.Core.Collections;

/// <summary>Son kopyalanan metinler; yalnızca bellekte durur.</summary>
public sealed class ClipboardHistory
{
    private const int MaxItems = 30;
    private const int MaxLength = 200_000;
    private readonly List<string> _items = [];

    public IReadOnlyList<string> Items => _items;

    public void Add(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLength) return;
        _items.Remove(text);
        _items.Insert(0, text);
        if (_items.Count > MaxItems) _items.RemoveAt(MaxItems);
    }

    public void Remove(string text) => _items.Remove(text);

    public void Clear() => _items.Clear();
}
