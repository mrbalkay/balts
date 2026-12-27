namespace YuzerAda.Core.Collections;

/// <summary>Raf dosyaları taşımaz veya kopyalamaz; yalnızca yollarını tutar.</summary>
public static class Shelf
{
    /// <summary>Yeni eklenen varsa true.</summary>
    public static bool Add(List<string> shelf, IEnumerable<string> paths)
    {
        var added = false;
        foreach (var path in paths)
        {
            if (shelf.Contains(path, StringComparer.OrdinalIgnoreCase)) continue;
            shelf.Insert(0, path);
            added = true;
        }
        return added;
    }
}
