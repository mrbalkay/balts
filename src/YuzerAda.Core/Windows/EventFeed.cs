namespace YuzerAda.Core.Windows;

/// <summary>Olay günlüğünden hangi kayıtların adada haber verileceği.</summary>
public enum EventAlerts { Off, Important, All }

/// <param name="Level">Windows'un düzeyi: 1 kritik, 2 hata, 3 uyarı.</param>
public sealed record LogEvent(string Log, DateTimeOffset At, string Source, int EventId, int Level, string Message);

public static class EventRules
{
    // Bir yöneticinin hemen bilmek isteyeceği kayıtlar; gerisi çoğu bilgisayarda her gün görülen gürültüdür.
    private static readonly Dictionary<(string Source, int Id), string> Known = new()
    {
        [("Microsoft-Windows-Kernel-Power", 41)] = "Bilgisayar düzgün kapanmadan yeniden başladı",
        [("EventLog", 6008)] = "Önceki kapanış beklenmedikti",
        [("Microsoft-Windows-WER-SystemErrorReporting", 1001)] = "Mavi ekran hatası oluştu",
        [("Service Control Manager", 7000)] = "Bir hizmet başlatılamadı",
        [("Service Control Manager", 7023)] = "Bir hizmet hatayla durdu",
        [("Service Control Manager", 7024)] = "Bir hizmet hatayla durdu",
        [("Service Control Manager", 7031)] = "Bir hizmet beklenmedik biçimde durdu",
        [("Service Control Manager", 7034)] = "Bir hizmet beklenmedik biçimde durdu",
        [("disk", 7)] = "Diskte bozuk bölüm bulundu",
        [("disk", 11)] = "Disk denetleyicisi hata verdi",
        [("disk", 51)] = "Diske yazılırken hata oluştu",
        [("disk", 52)] = "Disk arızalanmak üzere",
        [("disk", 153)] = "Disk işlemi yinelendi",
        [("disk", 157)] = "Disk beklenmedik biçimde çıkarıldı",
        [("Ntfs", 55)] = "Dosya sistemi bozulmuş",
        [("Microsoft-Windows-Ntfs", 55)] = "Dosya sistemi bozulmuş",
        [("volsnap", 25)] = "Gölge kopyalar silindi",
        [("Microsoft-Windows-WHEA-Logger", 1)] = "Donanım hatası oluştu",
        [("Microsoft-Windows-WHEA-Logger", 18)] = "Donanım hatası oluştu",
        [("Microsoft-Windows-WHEA-Logger", 20)] = "Donanım hatası oluştu",
        [("Microsoft-Windows-Resource-Exhaustion-Detector", 2004)] = "Bellek tükenmek üzere",
    };

    /// <summary>Düzeyi ne olursa olsun okunması gereken kayıt numaraları.</summary>
    public static IReadOnlyList<int> ImportantIds { get; } = [.. Known.Keys.Select(k => k.Id).Distinct()];

    public static bool IsImportant(LogEvent e) => e.Level == 1 || Known.ContainsKey((e.Source, e.EventId));

    public static bool IsProblem(LogEvent e) => e.Level is 1 or 2 || IsImportant(e);

    public static string Title(LogEvent e) => Known.TryGetValue((e.Source, e.EventId), out var title) ? title : $"{e.Source} hatası ({e.EventId})";

    /// <summary>İletinin ilk satırı; ileti yoksa kaynağı ve numarası.</summary>
    public static string Detail(LogEvent e) =>
        e.Message.Split('\n', '\r').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? $"{e.Source} · {e.EventId}";
}

/// <summary>Son sorunları tutar ve yenilerini, aynı kaydı yinelemeden duyurur.</summary>
public sealed class EventFeed(TimeProvider time)
{
    public const int Kept = 20;
    private const int KeptImportant = 10;
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(30);

    private readonly Dictionary<(string, int), DateTimeOffset> _told = [];
    private List<LogEvent> _recent = [];

    /// <summary>En yenisi başta.</summary>
    public IReadOnlyList<LogEvent> Recent => _recent;

    public IReadOnlyList<(string Title, string Detail)> Announce(IReadOnlyList<LogEvent> events, EventAlerts alerts)
    {
        var problems = events.Where(EventRules.IsProblem).ToList();
        // Sık yinelenen hatalar önemli kayıtları listeden düşürmesin.
        var all = problems.Concat(_recent).OrderByDescending(e => e.At).ToList();
        var important = all.Where(EventRules.IsImportant).Take(KeptImportant).ToList();
        _recent = [.. important.Concat(all.Except(important).Take(Kept - important.Count)).OrderByDescending(e => e.At)];
        if (alerts == EventAlerts.Off) return [];

        var now = time.GetUtcNow();
        List<LogEvent> fresh = [];
        foreach (var e in problems.Where(e => alerts == EventAlerts.All || EventRules.IsImportant(e)))
        {
            var key = (e.Source, e.EventId);
            if (_told.TryGetValue(key, out var last) && now - last < Quiet) continue;
            _told[key] = now;
            fresh.Add(e);
        }
        return fresh switch
        {
            [] => [],
            [var one] => [(EventRules.Title(one), EventRules.Detail(one))],
            _ => [($"Olay günlüğünde {fresh.Count} yeni sorun", string.Join(", ", fresh.Select(EventRules.Title).Distinct()))],
        };
    }
}
