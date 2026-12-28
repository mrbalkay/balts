namespace YuzerAda.Core.Commands;

/// <summary>Komut paletinin araması: Türkçe harfe ve büyük/küçük harfe duyarsız, en iyi eşleşme başta.</summary>
public static class PaletteSearch
{
    private const int MaxRecent = 20;
    private const int FuzzyRank = 6;

    /// <summary>
    /// Küçük harfe çevirir ve Türkçe harfleri ASCII benzerine indirir: "ISI", "ısı", "İsi" → "isi".
    /// Geçerli kültüre bakmaz; uzunluk değişmez.
    /// </summary>
    public static string Fold(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        for (var i = 0; i < span.Length; i++)
        {
            span[i] = source[i] switch
            {
                'İ' or 'I' or 'ı' or 'Î' or 'î' => 'i',
                'Ç' or 'ç' => 'c',
                'Ğ' or 'ğ' => 'g',
                'Ö' or 'ö' => 'o',
                'Ş' or 'ş' => 's',
                'Ü' or 'ü' or 'Û' or 'û' => 'u',
                'Â' or 'â' => 'a',
                var c => char.ToLowerInvariant(c),
            };
        }
    });

    /// <summary>
    /// Boş sorguda son kullanılanlar başta, gerisi katalog sırasında döner. Yoksa her sözcüğü başlıkta
    /// veya anahtar sözcüklerde geçenler; eşitlikte son kullanılan, sonra tür, sonra katalog sırası.
    /// </summary>
    public static IReadOnlyList<PaletteItem> Find(IReadOnlyList<PaletteItem> items, string? query, IReadOnlyList<string> recent, int limit = 8)
    {
        if (limit <= 0) return [];

        var words = Fold(query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var whole = string.Join(' ', words);
        var matches = items
            .Select((item, index) => (item, index, title: Fold(item.Title)))
            .Select(x => (x.item, x.index, x.title, rank: words.Length == 0 ? 0 : Rank(x.title, Fold(x.item.Keywords), words, whole)))
            .Where(x => x.rank >= 0)
            .ToList();

        // Hiçbir şey çıkmadıysa: harfler sırayla geçiyor mu ("gryn" → "Görev Yöneticisi").
        if (matches.Count == 0 && words is [{ Length: >= 3 } word])
        {
            matches = items
                .Select((item, index) => (item, index, title: Fold(item.Title), rank: FuzzyRank))
                .Where(x => IsSubsequence(word, x.title))
                .ToList();
        }

        return matches
            .OrderBy(x => x.rank)
            .ThenBy(x => x.rank == FuzzyRank ? x.title.Length : 0)
            .ThenBy(x => RecentIndex(recent, x.item.Id))
            .ThenBy(x => words.Length == 0 ? 0 : (int)x.item.Kind)
            .ThenBy(x => x.index)
            .Take(limit)
            .Select(x => x.item)
            .ToList();
    }

    /// <summary>Yazılan, bu satırın adının başı mı? "dns önb" bir sorguya da benzer ama hazır komutun adıdır.</summary>
    public static bool StartsTitle(PaletteItem item, string query)
    {
        var words = Fold(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 0 && Fold(item.Title).StartsWith(string.Join(' ', words), StringComparison.Ordinal);
    }

    /// <summary>Kimliği son kullanılanların başına alır; en çok 20 kayıt tutulur.</summary>
    public static void Remember(List<string> recent, string id)
    {
        recent.RemoveAll(r => r == id);
        recent.Insert(0, id);
        if (recent.Count > MaxRecent) recent.RemoveRange(MaxRecent, recent.Count - MaxRecent);
    }

    /// <summary>1 tam başlık, 2 başlığın başı, 3 sözcük başları, 4 başlığın içinde, 5 anahtar sözcüklerde; eşleşmezse -1.</summary>
    private static int Rank(string title, string keywords, string[] words, string whole)
    {
        if (!words.All(w => title.Contains(w) || keywords.Contains(w))) return -1;
        if (title == whole) return 1;
        if (title.StartsWith(whole, StringComparison.Ordinal)) return 2;

        var titleWords = title.Split(title.Where(c => !char.IsLetterOrDigit(c)).ToArray(), StringSplitOptions.RemoveEmptyEntries);
        if (words.All(w => titleWords.Any(t => t.StartsWith(w, StringComparison.Ordinal)))) return 3;
        return words.All(title.Contains) ? 4 : 5;
    }

    private static int RecentIndex(IReadOnlyList<string> recent, string id)
    {
        for (var i = 0; i < recent.Count; i++)
            if (recent[i] == id) return i;
        return int.MaxValue;
    }

    private static bool IsSubsequence(string letters, string text)
    {
        var next = 0;
        foreach (var c in text)
            if (c == letters[next] && ++next == letters.Length) return true;
        return false;
    }
}
