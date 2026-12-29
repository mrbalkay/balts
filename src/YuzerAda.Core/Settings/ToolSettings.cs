using YuzerAda.Core.Expiry;
using YuzerAda.Core.Health;
using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Net;
using YuzerAda.Core.Remote;
using YuzerAda.Core.Tools;
using YuzerAda.Core.Windows;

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

    /// <summary>Sertifikası ve alan adı izlenen adresler: "site.com", "posta.site.com:993".</summary>
    public List<string> Expiries { get; set; } = [];

    /// <summary>Hangi süre için hangi eşikte haber verildiği (ExpiryRules.Announce).</summary>
    public Dictionary<string, int> ExpiryAlerts { get; set; } = [];

    /// <summary>İzlenen Windows hizmetlerinin kısa adları.</summary>
    public List<string> Services { get; set; } = [];

    public EventAlerts EventAlerts { get; set; } = EventAlerts.Important;

    /// <summary>Her olay günlüğünün nereye kadar okunduğu; uygulama kapalıyken yazılanlar açılışta haber verilir.</summary>
    public Dictionary<string, DateTimeOffset> EventLogsReadUntil { get; set; } = [];

    public List<QuickCommand> Commands { get; set; } = [];

    /// <summary>Tek tıkla kopyalanan hazır metinler.</summary>
    public List<Snippet> Snippets { get; set; } = [];

    /// <summary>Ağdan uyandırılacak cihazlar (Wake-on-LAN).</summary>
    public List<WakeDevice> WakeDevices { get; set; } = [];

    /// <summary>Uzak masaüstü ve SSH bağlantıları.</summary>
    public List<RemoteConnection> Remotes { get; set; } = [];

    /// <summary>Diski, belleği ve hizmetleri uzaktan okunan Windows sunucuları.</summary>
    public List<string> HealthServers { get; set; } = [];

    /// <summary>Disk yüzde kaç dolunca haber verileceği.</summary>
    public int HealthDiskPercent { get; set; } = 90;

    /// <summary>Dolduğu haber verilmiş diskler (HealthBoard).</summary>
    public List<string> HealthAlerts { get; set; } = [];

    /// <summary>
    /// Active Directory sunucusu ya da etki alanı ("sunucu", "sunucu:kapı"); boşsa oturum açılan etki alanı.
    /// </summary>
    public string DirectoryServer { get; set; } = "";

    public PasswordOptions Password { get; set; } = new();

    /// <summary>
    /// Eylem kimliği → kısayol ("Ctrl+Alt+Space"). Kaydı olmayan eylem varsayılan kısayolunu kullanır;
    /// boş metin kısayolun kaldırıldığını gösterir.
    /// </summary>
    public Dictionary<string, string> Hotkeys { get; set; } = [];

    /// <summary>Komut paletinde son kullanılanların kimlikleri; en yenisi başta.</summary>
    public List<string> Recent { get; set; } = [];

    public const int MaxCommands = 100;
    public const int MaxServices = 30;

    internal void Normalize()
    {
        Monitors = (Monitors ?? []).Where(m => m is { Name: not null } && !string.IsNullOrWhiteSpace(m.Address))
            .DistinctBy(m => EndpointParser.Key(m.Address)).Take(MonitorTargets.Limit).ToList();
        Expiries = (Expiries ?? []).Select(e => ExpiryTargets.Parse(e, true)?.Name).OfType<string>().Distinct().Take(ExpiryTargets.Limit).ToList();
        ExpiryAlerts ??= [];
        EventLogsReadUntil ??= [];
        Services = (Services ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxServices).ToList();
        if (!Enum.IsDefined(EventAlerts)) EventAlerts = EventAlerts.Important;
        MonitorIntervalSeconds = Math.Clamp(MonitorIntervalSeconds, 10, 3600);
        Commands = (Commands ?? [])
            .Where(c => c is { Arguments: not null } && !string.IsNullOrWhiteSpace(c.Name) && !string.IsNullOrWhiteSpace(c.Target)).Take(MaxCommands).ToList();
        Snippets = Core.Tools.Snippets.Clean(Snippets);
        WakeDevices = WakeOnLan.Clean(WakeDevices);
        Remotes = RemoteConnections.Clean(Remotes);
        HealthServers = Health.HealthServers.Clean(HealthServers);
        HealthDiskPercent = Math.Clamp(HealthDiskPercent, 50, 99);
        HealthAlerts = (HealthAlerts ?? []).Where(a => a is not null).Distinct().ToList();
        DirectoryServer = (DirectoryServer ?? "").Trim();
        (Password ??= new PasswordOptions()).Normalize();
        Hotkeys = (Hotkeys ?? []).ToDictionary(p => p.Key, p => p.Value ?? "");
        Recent = (Recent ?? []).Where(id => !string.IsNullOrEmpty(id)).Distinct().Take(20).ToList();
    }
}
