namespace YuzerAda.Core.Hotkeys;

/// <summary>
/// Ayarlardaki kısayol kayıtlarını (eylem kimliği → kısayol) yorumlar. Kaydı olmayan eylem varsayılanını kullanır;
/// boş, okunamayan ya da kaydedilemeyen değer kısayolun kaldırıldığını gösterir.
/// </summary>
public static class HotkeyMap
{
    /// <summary>Eylemin geçerli kısayolu; yoksa null.</summary>
    public static HotkeyGesture? Resolve(IReadOnlyDictionary<string, string> stored, string id, string defaultGesture) =>
        Usable(stored.TryGetValue(id, out var text) ? text : defaultGesture);

    /// <summary>
    /// Windows'a kaydedilecek kısayollar, <paramref name="known"/> sırasıyla. Aynı birleşimi iki eylem isterse
    /// ilki alır; artık bilinmeyen eylemlerin kayıtları yok sayılır.
    /// </summary>
    public static IReadOnlyList<(string Id, HotkeyGesture Gesture)> Effective(
        IReadOnlyDictionary<string, string> stored, IEnumerable<(string Id, string Default)> known)
    {
        List<(string, HotkeyGesture)> result = [];
        HashSet<HotkeyGesture> taken = [];
        foreach (var (id, fallback) in known)
            if (Resolve(stored, id, fallback) is { } gesture && taken.Add(gesture)) result.Add((id, gesture));
        return result;
    }

    /// <summary>
    /// Yeni sürümle gelen varsayılan tuşlar, kullanıcının daha önce başka bir eyleme verdiği tuşları elinden almaz:
    /// çakışan varsayılan boş bırakılır. Bir şey değiştiyse true.
    /// </summary>
    public static bool YieldDefaults(Dictionary<string, string> stored, IReadOnlyList<(string Id, string Default)> known)
    {
        var chosen = known.Where(k => stored.ContainsKey(k.Id)).Select(k => Usable(stored[k.Id])).OfType<HotkeyGesture>().ToHashSet();
        var losers = known.Where(k => !stored.ContainsKey(k.Id) && Usable(k.Default) is { } gesture && chosen.Contains(gesture)).ToList();
        foreach (var (id, _) in losers) stored[id] = "";
        return losers.Count > 0;
    }

    /// <summary>Bu birleşimi kullanan başka eylemin kimliği; yoksa null.</summary>
    public static string? Conflict(
        IReadOnlyDictionary<string, string> stored, IEnumerable<(string Id, string Default)> known, string id, HotkeyGesture gesture) =>
        known.Where(k => k.Id != id && Resolve(stored, k.Id, k.Default) == gesture).Select(k => k.Id).FirstOrDefault();

    /// <summary>
    /// Kısayolu atar (null: kaldırır). Sonuç varsayılanla aynıysa kayıt silinir; ayarlarda yalnızca
    /// varsayılandan farklı olanlar tutulur.
    /// </summary>
    public static void Assign(Dictionary<string, string> stored, string id, HotkeyGesture? gesture, string defaultGesture)
    {
        if (gesture is { IsValid: false }) gesture = null;
        if (gesture == Usable(defaultGesture)) stored.Remove(id);
        else stored[id] = gesture?.ToString() ?? "";
    }

    /// <summary>Sıradaki seçeneklerden hem uygulamada hem Windows'ta boş olan ilki; yoksa null.</summary>
    public static HotkeyGesture? FirstFree(IReadOnlyDictionary<string, string> stored, IReadOnlyList<(string Id, string Default)> known, string id,
        IEnumerable<string> choices, Func<HotkeyGesture, bool> isFree)
    {
        foreach (var choice in choices)
            if (Usable(choice) is { } gesture && Conflict(stored, known, id, gesture) is null && isFree(gesture)) return gesture;
        return null;
    }

    private static HotkeyGesture? Usable(string? text) =>
        HotkeyGesture.TryParse(text, out var gesture) && gesture.IsValid ? gesture : null;
}
