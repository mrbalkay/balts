using YuzerAda.Core.Monitoring;

namespace YuzerAda.Core.Settings;

/// <summary>İzlenen sunucu veya servis. Address: "host", "host:port" veya "http(s)://..." biçimindedir.</summary>
public sealed class MonitorTarget
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
}

/// <summary>Kullanıcının eklediği hızlı komut.</summary>
public sealed class QuickCommand
{
    public string Name { get; set; } = "";
    public string Target { get; set; } = "";
    public string Arguments { get; set; } = "";

    /// <summary>Yönetici olarak çalışır; Windows her seferinde onay ister.</summary>
    public bool Admin { get; set; }
}

/// <summary>BT araçlarının ayarları: izleme, hızlı komutlar, kısayol tuşları.</summary>
public sealed class ToolSettings
{
    public List<MonitorTarget> Monitors { get; set; } = [];

    /// <summary>İzlenenlerin kaç saniyede bir yoklandığı.</summary>
    public int MonitorIntervalSeconds { get; set; } = 30;

    public List<QuickCommand> Commands { get; set; } = [];

    /// <summary>
    /// Eylem kimliği → kısayol ("Ctrl+Alt+Space"). Kaydı olmayan eylem varsayılan kısayolunu kullanır;
    /// boş metin kısayolun kaldırıldığını gösterir.
    /// </summary>
    public Dictionary<string, string> Hotkeys { get; set; } = [];

    /// <summary>Komut paletinde son kullanılanların kimlikleri; en yenisi başta.</summary>
    public List<string> Recent { get; set; } = [];

    public const int MaxCommands = 100;

    internal void Normalize()
    {
        Monitors = (Monitors ?? []).Where(m => m is { Name: not null } && !string.IsNullOrWhiteSpace(m.Address))
            .DistinctBy(m => EndpointParser.Key(m.Address)).Take(MonitorTargets.Limit).ToList();
        MonitorIntervalSeconds = Math.Clamp(MonitorIntervalSeconds, 10, 3600);
        Commands = (Commands ?? [])
            .Where(c => c is { Arguments: not null } && !string.IsNullOrWhiteSpace(c.Name) && !string.IsNullOrWhiteSpace(c.Target)).Take(MaxCommands).ToList();
        Hotkeys = (Hotkeys ?? []).ToDictionary(p => p.Key, p => p.Value ?? "");
        Recent = (Recent ?? []).Where(id => !string.IsNullOrEmpty(id)).Distinct().Take(20).ToList();
    }
}
