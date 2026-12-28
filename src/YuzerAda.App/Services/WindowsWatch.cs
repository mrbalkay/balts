using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Windows.Threading;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Windows;

namespace YuzerAda.App.Services;

/// <summary>Seçilen Windows hizmetlerini ve olay günlüğündeki sorunları izler. Okumalar arka planda, olaylar arayüz iş parçacığındadır.</summary>
public sealed class WindowsWatch : IDisposable
{
    private const int MaxEvents = 60;
    private const int MaxImportant = 200;
    private const int MaxWalk = 500;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan History = TimeSpan.FromHours(24);
    private static readonly TimeSpan LongestAbsence = TimeSpan.FromDays(7);
    private static readonly string[] Logs = ["System", "Application"];

    private readonly ToolSettings _settings;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly HashSet<Type> _logged = [];
    private readonly Action _save;
    // Yalnızca okuma sürmezken değişir; okuma sırasında başka iş parçacığından okunur.
    private readonly Dictionary<string, LogPosition> _positions = [];
    private bool _busy;
    private bool _again;
    private bool _disposed;

    public WindowsWatch(ToolSettings settings, Action save)
    {
        (_settings, _save) = (settings, save);
        _timer.Tick += (_, _) => CheckNow();
    }

    public ServiceBoard Services { get; } = new(TimeProvider.System);

    public EventFeed Events { get; } = new(TimeProvider.System);

    public event Action? Changed;

    /// <summary>Bir hizmet durdu ya da döndü, veya günlüğe önemli bir kayıt düştü.</summary>
    public event Action<string, string, string>? Alert;

    public void Start() => _timer.Start();

    public void Dispose()
    {
        _disposed = true;
        _timer.Stop();
    }

    public async void CheckNow()
    {
        _again = true;
        if (_busy || _disposed) return;
        _busy = true;
        _timer.Interval = Interval;
        try
        {
            while (_again && !_disposed)
            {
                _again = false;
                await CheckAsync();
            }
        }
        catch (Exception e)
        {
            if (_logged.Add(e.GetType())) Log.Error("Hizmetler veya olay günlüğü okunamadı", e);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task CheckAsync()
    {
        var names = _settings.Services.ToArray();
        var now = DateTimeOffset.Now;
        // Hizmetler okunamazsa günlük, günlük okunamazsa hizmetler izlenmeye devam eder.
        var (services, logs) = await Task.Run(() => (Try(() => ReadServices(names)), Logs.Select(l => (Log: l, Read: Try(() => ReadLog(l, now)))).ToList()));
        if (_disposed) return;

        if (services is not null)
        {
            // Okuma sürerken listeden çıkarılan hizmet geri gelmesin.
            var changes = Services.Update([.. services.Where(s => _settings.Services.Contains(s.Name, StringComparer.OrdinalIgnoreCase))]);
            foreach (var (title, detail) in ServiceBoard.Announce(changes)) Alert?.Invoke("Windows hizmeti", title, detail);
        }

        List<LogEvent> old = [], events = [];
        foreach (var (log, read) in logs)
        {
            if (read is null) continue;
            // Açılışta liste son günün kayıtlarıyla dolar; yalnızca uygulama kapalıyken yazılanlar haber verilir.
            var seen = _positions.ContainsKey(log) ? DateTimeOffset.MinValue : _settings.EventLogsReadUntil.GetValueOrDefault(log, now);
            foreach (var e in read.Events) (e.At <= seen ? old : events).Add(e);
            _positions[log] = read.Position;
            _settings.EventLogsReadUntil[log] = read.Position.At;
        }
        if (old.Count > 0) Events.Announce(old, EventAlerts.Off);
        var news = events.Count > 0 ? Events.Announce(events, _settings.EventAlerts) : [];
        if (news.Count > 0) _save(); // Bilgisayar düzgün kapanmazsa aynı haber açılışta yinelenmesin.
        foreach (var (title, detail) in news) Alert?.Invoke("Olay günlüğü", title, detail);
        Changed?.Invoke();
    }

    private T? Try<T>(Func<T> read) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception e)
        {
            lock (_logged)
            {
                if (_logged.Add(e.GetType())) Log.Error("Hizmetler veya olay günlüğü okunamadı", e);
            }
            return null;
        }
    }

    private static List<ServiceReading> ReadServices(string[] names)
    {
        if (names.Length == 0) return [];
        var all = WindowsServices.All().ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        return [.. names.Select(n => all.TryGetValue(n, out var s) ? s : new ServiceReading(n, n, ServiceState.Missing))];
    }

    /// <summary>
    /// Günlüğün son okunandan sonraki kayıtları. Önce yalnızca en yeni kayda bakılır: yeni bir şey yoksa iş orada biter,
    /// çünkü Windows süzgeçli bir sorguda bütün günlüğü baştan sona tarar.
    /// </summary>
    private LogRead ReadLog(string log, DateTimeOffset now)
    {
        var last = _positions.GetValueOrDefault(log);
        using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName) { ReverseDirection = true }) { BatchSize = 4 };
        var record = reader.ReadEvent();
        if (record is null) return new LogRead([], last ?? new LogPosition(0, now));
        var newest = new LogPosition(record.RecordId ?? 0, record.TimeCreated is { } at ? new DateTimeOffset(at) : now);

        List<LogEvent> events = [];
        if (last is not null && newest.Id >= last.Id)
        {
            var walked = 0;
            for (; record is not null && (record.RecordId ?? 0) > last.Id && walked < MaxWalk; record = reader.ReadEvent(), walked++)
            {
                using (record) Add(events, log, record);
            }
            record?.Dispose();
            if (walked < MaxWalk) return new LogRead(events, newest);
            events.Clear(); // Kısa sürede çok fazla kayıt; süzgeçli sorgu daha hızlıdır.
        }
        else
        {
            record.Dispose(); // Açılış ya da silinmiş günlük.
        }

        var after = last?.At ?? Earliest(log, now);
        var seen = new HashSet<long>();
        // Önemli kayıtlar ayrıca aranır: sık yinelenen hatalar okuma sınırını doldurup onları gizlemesin.
        // Windows bir sorguda sınırlı sayıda koşul kabul eder; numaralar bölünerek sorulur.
        foreach (var ids in EventRules.ImportantIds.Chunk(10))
            Query("(" + string.Join(" or ", ids.Select(i => $"EventID={i}")) + ")", MaxImportant, importantOnly: true);
        Query("(Level=1)", MaxImportant, importantOnly: true);
        Query("(Level=1 or Level=2)", MaxEvents, importantOnly: false);
        return new LogRead(events, newest);

        void Query(string condition, int limit, bool importantOnly)
        {
            var time = after.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture);
            using var found = new EventLogReader(new EventLogQuery(log, PathType.LogName, $"*[System[{condition} and TimeCreated[@SystemTime > '{time}']]]") { ReverseDirection = true });
            for (var i = 0; i < limit && found.ReadEvent() is { } r; i++)
            {
                using (r)
                {
                    // Sorgudan önce bakılan en yeni kayıttan sonrası bir sonraki turda gelir.
                    if (r.RecordId is not { } id || id > newest.Id || seen.Contains(id)) continue;
                    if (Add(events, log, r, importantOnly)) seen.Add(id);
                }
            }
        }
    }

    private static bool Add(List<LogEvent> events, string log, EventRecord record, bool importantOnly = false)
    {
        if (record.TimeCreated is not { } at) return false;
        var e = new LogEvent(log, new DateTimeOffset(at), record.ProviderName ?? "", record.Id, record.Level ?? 0, "");
        if (!(importantOnly ? EventRules.IsImportant(e) : EventRules.IsProblem(e))) return false;
        events.Add(e with { Message = Message(record) }); // Açıklamayı bulmak pahalıdır; yalnızca gösterilecekler için.
        return true;
    }

    private DateTimeOffset Earliest(string log, DateTimeOffset now)
    {
        var day = now - History;
        if (!_settings.EventLogsReadUntil.TryGetValue(log, out var seen) || seen > day) return day;
        return seen > now - LongestAbsence ? seen : now - LongestAbsence;
    }

    private sealed record LogPosition(long Id, DateTimeOffset At);

    private sealed record LogRead(List<LogEvent> Events, LogPosition Position);

    private static string Message(EventRecord record)
    {
        try
        {
            // Açıklama kaynağı kaldırılmış programlarda bulunamaz; o zaman kaydın kendi verisi gösterilir.
            var text = record.FormatDescription();
            if (string.IsNullOrWhiteSpace(text)) text = string.Join(" ", record.Properties.Select(p => p.Value).OfType<string>());
            return text.Length > 600 ? text[..600] + "…" : text;
        }
        catch (Exception e) when (e is EventLogException or UnauthorizedAccessException)
        {
            return "";
        }
    }
}
