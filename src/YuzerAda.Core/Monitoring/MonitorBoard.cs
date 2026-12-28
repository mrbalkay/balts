using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Monitoring;

public enum MonitorStatus { Unknown, Up, Down }

/// <summary>Tek yoklamanın sonucu. Error kısa bir nedendir: "zaman aşımı", "HTTP 503", "bağlantı reddedildi".</summary>
public readonly record struct ProbeResult(bool Ok, TimeSpan Latency, string? Error = null);

/// <summary>Kullanıcıya duyurulacak durum değişimi.</summary>
public sealed record MonitorEvent(MonitorTarget Target, bool IsDown, string Title, string Detail);

/// <summary>İzlenen bir adresin son durumu; yalnızca pano değiştirir.</summary>
public sealed class MonitorEntry
{
    private const int HistoryLength = 30;

    private readonly List<double> _history = [];
    private int _failures;
    private DateTimeOffset _failingSince;
    private DateTimeOffset _countedAt;

    internal MonitorEntry(MonitorTarget target, DateTimeOffset now) => (Target, Key, Since) = (target, EndpointParser.Key(target.Address), now);

    /// <summary>Durumun ait olduğu adres. Target yerinde düzenlenebildiği için ayrıca tutulur.</summary>
    internal string Key { get; }

    public MonitorTarget Target { get; internal set; }

    public MonitorStatus Status { get; private set; }

    /// <summary>Son başarılı yoklamanın süresi; kapalıyken de durur.</summary>
    public TimeSpan? Latency { get; private set; }

    /// <summary>Kapalıyken son hatanın nedeni; diğer durumlarda null.</summary>
    public string? Error { get; private set; }

    /// <summary>Durumun en son değiştiği an; kapalıyken yanıtsız kalan ilk yoklama.</summary>
    public DateTimeOffset Since { get; private set; }

    /// <summary>Son yoklamaların süresi (ms), eskiden yeniye; başarısız yoklama 0'dır.</summary>
    public IReadOnlyList<double> History => _history;

    internal MonitorEvent? Apply(ProbeResult result, DateTimeOffset now, TimeSpan failureGap)
    {
        if (_history.Count == HistoryLength) _history.RemoveAt(0);
        _history.Add(result.Ok ? result.Latency.TotalMilliseconds : 0);
        var name = string.IsNullOrWhiteSpace(Target.Name) ? Target.Address : Target.Name;

        if (result.Ok)
        {
            var (was, downtime) = (Status, now - Since);
            (_failures, Latency, Error) = (0, result.Latency, null);
            if (was == MonitorStatus.Up) return null;
            (Status, Since) = (MonitorStatus.Up, now);
            return was == MonitorStatus.Down
                ? new MonitorEvent(Target, false, $"{name} yeniden erişilebilir", $"{MonitorText.Duration(downtime)} kapalıydı")
                : null;
        }

        var reason = string.IsNullOrWhiteSpace(result.Error) ? null : result.Error.Trim();
        if (Status == MonitorStatus.Down)
        {
            Error = reason;
            return null;
        }
        if (_failures == 0) _failingSince = now;
        else if ((now - _countedAt).Duration() < failureGap) return null;
        _countedAt = now;
        _failures++;
        if (_failures < MonitorBoard.FailuresBeforeDown) return null;
        (Status, Since, Error) = (MonitorStatus.Down, _failingSince, reason);
        return new MonitorEvent(Target, true, $"{name} yanıt vermiyor", reason is null ? Target.Address : $"{Target.Address} · {reason}");
    }
}

/// <summary>
/// Yoklama sonuçlarını durumlara ve duyurulara çevirir; yoklamanın kendisini yapmaz.
/// Eşzamanlı çağrıya göre yazılmadı: Sync ve Report aynı iş parçacığından çağrılmalıdır.
/// </summary>
/// <param name="failureGap">Bundan yakın iki hata tek sayılır; elle başlatılan art arda turlar alarm vermesin.</param>
public sealed class MonitorBoard(TimeProvider time, TimeSpan failureGap = default)
{
    /// <summary>Kayıp tek paket alarm vermesin diye art arda bu kadar hata beklenir.</summary>
    public const int FailuresBeforeDown = 2;

    private List<MonitorEntry> _entries = [];

    /// <summary>Sync'e verilen sırayla.</summary>
    public IReadOnlyList<MonitorEntry> Entries => _entries;

    public int DownCount => _entries.Count(e => e.Status == MonitorStatus.Down);

    public string Summary => (_entries.Count, DownCount) switch
    {
        (0, _) => "İzlenen adres yok",
        _ when _entries.All(e => e.Status == MonitorStatus.Unknown) => "Denetleniyor…",
        (var n, 0) when _entries.Count(e => e.Status == MonitorStatus.Unknown) is > 0 and var waiting => $"{n} adres · {waiting} tanesi denetleniyor",
        (var n, 0) => $"{n} adres · hepsi erişilebilir",
        var (n, down) => $"{n} adresten {down} tanesi yanıt vermiyor",
    };

    /// <summary>Listeyi ayarlarla eşler: adresi değişmeyenin durumu korunur, yenisi Unknown başlar, silinen düşer.</summary>
    public void Sync(IReadOnlyList<MonitorTarget> targets)
    {
        var now = time.GetUtcNow();
        List<MonitorEntry> entries = [];
        foreach (var target in targets.DistinctBy(t => EndpointParser.Key(t.Address)))
        {
            var entry = Find(target) ?? new MonitorEntry(target, now);
            entry.Target = target;
            entries.Add(entry);
        }
        _entries = entries;
    }

    /// <summary>Duyurulacak bir değişim yoksa null. Panoda olmayan hedefin (yoklaması sürerken silinmiş) sonucu yok sayılır.</summary>
    public MonitorEvent? Report(MonitorTarget target, ProbeResult result) => Find(target)?.Apply(result, time.GetUtcNow(), failureGap);

    private MonitorEntry? Find(MonitorTarget target)
    {
        var key = EndpointParser.Key(target.Address);
        return _entries.Find(e => e.Key == key);
    }
}
