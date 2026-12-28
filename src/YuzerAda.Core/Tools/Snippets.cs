using YuzerAda.Core.Display;

namespace YuzerAda.Core.Tools;

/// <summary>Tek tıkla kopyalanan hazır metin.</summary>
public sealed class Snippet
{
    public string Name { get; set; } = "";
    public string Text { get; set; } = "";
}

public static class Snippets
{
    public const int Limit = 100;
    public const int MaxText = 10_000;

    /// <summary>Ad boşsa metnin ilk satırı ad olur. Başka bir metnin adı alınmaz; kayıtlı metin sessizce ezilmesin.</summary>
    /// <param name="editing">Düzenlenen metnin eski adı; adı değiştirildiyse eskisi kalmasın.</param>
    public static bool TrySave(List<Snippet> list, string? name, string? text, string? editing, out string error)
    {
        text = (text ?? "").Trim();
        name = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var old = editing is null ? null : list.Find(s => IsSame(s.Name, editing));
        bool Taken(string n) => list.Exists(s => s != old && IsSame(s.Name, n));
        if (name.Length == 0)
        {
            var title = name = Title(text);
            for (var i = 2; Taken(name); i++) name = $"{title} ({i})";
        }
        if (text.Length == 0) error = "Metni yaz.";
        else if (text.Length > MaxText) error = $"Metin en çok {MaxText} karakter olabilir.";
        else if (Taken(name)) error = "Bu adda başka bir metin var.";
        else if (old is not null)
        {
            error = "";
            (old.Name, old.Text) = (name, text);
        }
        else if (list.Count >= Limit) error = $"En çok {Limit} metin saklanabilir.";
        else
        {
            error = "";
            list.Add(new Snippet { Name = name, Text = text });
        }
        return error.Length == 0;
    }

    /// <summary>{tarih} ve {saat} kopyalandığı andaki değerleriyle yazılır.</summary>
    public static string Expand(string text, DateTime now) => text
        .Replace("{tarih}", now.ToString("dd.MM.yyyy", Format.Turkish), StringComparison.OrdinalIgnoreCase)
        .Replace("{saat}", now.ToString("HH:mm", Format.Turkish), StringComparison.OrdinalIgnoreCase);

    public static bool IsSame(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Listede ve palette görünen tek satırlık önizleme.</summary>
    public static string Preview(string text)
    {
        var line = string.Join(' ', text.Split((char[]?)null, 40, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= 120 ? line : Cut(line, 120) + "…";
    }

    internal static List<Snippet> Clean(List<Snippet>? list) =>
        [.. (list ?? []).Where(s => s is { Text: not null } && !string.IsNullOrWhiteSpace(s.Name) && !string.IsNullOrWhiteSpace(s.Text))
            .DistinctBy(s => s.Name, StringComparer.OrdinalIgnoreCase).Take(Limit)];

    private static string Title(string text)
    {
        var line = text.Split('\n', '\r')[0].Trim();
        return line.Length <= 40 ? line : Cut(line, 40).TrimEnd() + "…";
    }

    // Emoji gibi iki char tutan işaretler ortadan bölünmez.
    private static string Cut(string text, int length) => text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];
}
