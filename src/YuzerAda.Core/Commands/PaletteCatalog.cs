using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Remote;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Tools;

namespace YuzerAda.Core.Commands;

/// <summary>Sıra, eşit sonuçların palette hangi türden başlayarak dizileceğini de belirler.</summary>
public enum PaletteKind { Action, Command, App, Monitor, Note, Snippet, Wake, Remote }

/// <summary>Palette bir satır. Keywords: aramada başlığa ek olarak bakılan yazı.</summary>
public sealed record PaletteItem(string Id, string Title, string Subtitle, PaletteKind Kind, string Keywords = "");

/// <summary>Palette aranabilen her şeyi ayarlardan derler.</summary>
public static class PaletteCatalog
{
    private const int TitleLength = 60;
    private const int KeywordLength = 200;

    /// <summary>Kimlikler tektir; aynı kimliği taşıyan sonraki kayıt ve aynı komutun ikincisi atlanır.</summary>
    public static IReadOnlyList<PaletteItem> Build(AppSettings settings)
    {
        List<PaletteItem> items = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        void Add(PaletteItem item)
        {
            if (seen.Add(item.Id)) items.Add(item);
        }

        foreach (var a in AppActions.All) Add(new(a.Id, a.Title, "Eylem", PaletteKind.Action, a.Keywords));

        foreach (var c in Commands(settings))
            Add(new(CommandId(c), c.Name, c.Admin ? "Komut · yönetici" : "Komut", PaletteKind.Command, $"{c.Target} {c.Arguments}".TrimEnd()));

        foreach (var a in settings.Apps.DistinctBy(a => a.Target, StringComparer.OrdinalIgnoreCase))
            Add(new("app:" + a.Target, Named(a.Name, a.Target), "Uygulama", PaletteKind.App, a.Target.TrimEnd('\\', '/').Split('\\', '/')[^1]));

        foreach (var m in settings.Tools.Monitors.DistinctBy(m => EndpointParser.Key(m.Address)))
            Add(new("monitor:" + m.Address, Named(m.Name, m.Address), m.Address, PaletteKind.Monitor, m.Address));

        foreach (var s in settings.Tools.Snippets)
            Add(new(SnippetId(s), s.Name, "Hazır metin · kopyala", PaletteKind.Snippet, Snippets.Preview(s.Text)));

        foreach (var d in settings.Tools.WakeDevices)
            Add(new("wake:" + d.Mac, "Uyandır: " + d.Name, "Wake-on-LAN", PaletteKind.Wake, d.Mac));

        foreach (var r in settings.Tools.Remotes)
            Add(new(RemoteConnections.Id(r), r.Name, (r.Kind == RemoteKind.Rdp ? "Uzak masaüstü" : "SSH") + " · bağlan", PaletteKind.Remote, RemoteConnections.Address(r)));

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

    public static string SnippetId(Snippet s) => "text:" + s.Name;

    /// <summary>Hazır ve kullanıcının eklediği komutlar; aynı işi yapanın ilki.</summary>
    public static IEnumerable<QuickCommand> Commands(AppSettings settings) =>
        BuiltInCommands.All.Concat(settings.Tools.Commands).DistinctBy(CommandKey);

    /// <summary>Aynı işi mi yapıyorlar? Program adında harf büyüklüğü önemsizdir, parametrelerde önemlidir ("-p", "-P").</summary>
    public static bool IsSame(QuickCommand a, QuickCommand b) => CommandKey(a) == CommandKey(b);

    /// <summary>
    /// Silinmiş komut, uygulama ve adreslerin kısayol ve son kullanılan kayıtlarını atar. Kimlikler komut satırının
    /// tamamını taşır; silinen komutun içindeki parola ayar dosyasında kalmamalıdır.
    /// </summary>
    public static void Prune(AppSettings settings)
    {
        var ids = Build(settings).Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in settings.Tools.Hotkeys.Keys.Where(id => !ids.Contains(id)).ToList()) settings.Tools.Hotkeys.Remove(id);
        settings.Tools.Recent.RemoveAll(id => !ids.Contains(id));
    }

    private static (string, string, bool) CommandKey(QuickCommand c) => (c.Target.ToUpperInvariant(), c.Arguments, c.Admin);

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
