using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Commands;

/// <summary>Sıra, eşit sonuçların palette hangi türden başlayarak dizileceğini de belirler.</summary>
public enum PaletteKind { Action, Command, App, Monitor, Note }

/// <summary>Palette bir satır. Keywords: aramada başlığa ek olarak bakılan yazı.</summary>
public sealed record PaletteItem(string Id, string Title, string Subtitle, PaletteKind Kind, string Keywords = "");

/// <summary>Palette aranabilen her şeyi ayarlardan derler.</summary>
public static class PaletteCatalog
{
    private const int TitleLength = 60;
    private const int KeywordLength = 200;

    /// <summary>Kimlikler tektir; aynı kimliği taşıyan sonraki kayıt (büyük/küçük harf ayrımı olmadan) atlanır.</summary>
    public static IReadOnlyList<PaletteItem> Build(AppSettings settings)
    {
        List<PaletteItem> items = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        void Add(PaletteItem item)
        {
            if (seen.Add(item.Id)) items.Add(item);
        }

        foreach (var a in AppActions.All) Add(new(a.Id, a.Title, "Eylem", PaletteKind.Action, a.Keywords));

        foreach (var c in BuiltInCommands.All.Concat(settings.Tools.Commands))
            Add(new(CommandId(c), c.Name, c.Admin ? "Komut · yönetici" : "Komut", PaletteKind.Command, $"{c.Target} {c.Arguments}".TrimEnd()));

        foreach (var a in settings.Apps)
            Add(new("app:" + a.Target, Named(a.Name, a.Target), "Uygulama", PaletteKind.App, a.Target.TrimEnd('\\', '/').Split('\\', '/')[^1]));

        foreach (var m in settings.Tools.Monitors)
            Add(new("monitor:" + m.Address, Named(m.Name, m.Address), m.Address, PaletteKind.Monitor, m.Address));

        string[] notes = [settings.Notes, .. settings.MoreNotes];
        for (var page = 0; page < notes.Length; page++)
        {
            var note = notes[page];
            if (!string.IsNullOrWhiteSpace(note))
                Add(new($"note:{page}", NoteTitle(note), "Not", PaletteKind.Note, note[..Math.Min(KeywordLength, note.Length)]));
        }
        return items;
    }

    /// <summary>
    /// Ada bağlı değildir; yeniden adlandırılan komut son kullanılanlardan düşmez.
    /// Yönetici olarak çalışan, aynı hedefin olağan çalışanından ayrı bir komuttur.
    /// </summary>
    public static string CommandId(QuickCommand c) => $"cmd:{(c.Admin ? "admin:" : "")}{c.Target}|{c.Arguments}";

    private static string Named(string name, string fallback) => string.IsNullOrWhiteSpace(name) ? fallback : name;

    private static string NoteTitle(string note)
    {
        var line = note.Split('\n', '\r').Select(l => l.Trim()).First(l => l.Length > 0);
        if (line.Length <= TitleLength) return line;
        // Emoji gibi iki char tutan işaretler ortadan bölünmez.
        var cut = char.IsHighSurrogate(line[TitleLength - 1]) ? TitleLength - 1 : TitleLength;
        return line[..cut].TrimEnd() + "…";
    }
}
