namespace YuzerAda.Core.Settings;

/// <summary>Target: dosya yolu veya Başlat menüsündeki uygulama kimliği.</summary>
public sealed class AppShortcut
{
    public string Name { get; set; } = "";
    public string Target { get; set; } = "";

    /// <summary>Zaten varsa eklemez ve false döner. Ad boşsa dosya adından alınır.</summary>
    public static bool Add(List<AppShortcut> apps, string name, string target)
    {
        if (apps.Any(a => string.Equals(a.Target, target, StringComparison.OrdinalIgnoreCase))) return false;
        if (name.Length == 0)
        {
            name = target.TrimEnd('\\').Split('\\', '/')[^1];
            foreach (var extension in (string[])[".lnk", ".exe", ".url"])
                if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name = name[..^extension.Length];
        }
        apps.Add(new AppShortcut { Name = name, Target = target });
        return true;
    }
}
