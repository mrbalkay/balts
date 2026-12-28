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
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan History = TimeSpan.FromHours(24);
    private static readonly TimeSpan LongestAbsence = TimeSpan.FromDays(7);
    private static readonly string[] Logs = ["System", "Application"];

    private readonly ToolSettings _settings;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly HashSet<Type> _logged = [];
    private DateTimeOffset? _readUntil;
    private bool _busy;
    private bool _again;
    private bool _disposed;

    public WindowsWatch(ToolSettings settings)
    {
        _settings = settings;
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
        var first = _readUntil is null;
        var now = DateTimeOffset.Now;
        var from = _readUntil ?? Earliest(now);
        var (services, events) = await Task.Run(() => (ReadServices(names), ReadEvents(from)));
        if (_disposed) return;

        // Okuma sürerken listeden çıkarılan hizmet geri gelmesin.
        var changes = Services.Update([.. services.Where(s => _settings.Services.Contains(s.Name, StringComparer.OrdinalIgnoreCase))]);
        foreach (var change in changes) Alert?.Invoke("Windows hizmeti", change.Title, change.Detail);

        List<(string Title, string Detail)> news = [];
        if (first)
        {
            // Açılışta liste son günün kayıtlarıyla dolar; yalnızca uygulama kapalıyken yazılanlar haber verilir.
            var seen = _settings.EventsReadUntil ?? now;
            Events.Announce([.. events.Where(e => e.At <= seen)], EventAlerts.Off);
            news.AddRange(Events.Announce([.. events.Where(e => e.At > seen)], _settings.EventAlerts));
        }
        else
        {
            news.AddRange(Events.Announce(events, _settings.EventAlerts));
        }
        _settings.EventsReadUntil = _readUntil = events.Count > 0 ? events.Max(e => e.At) : first ? now : _readUntil;
        foreach (var (title, detail) in news) Alert?.Invoke("Olay günlüğü", title, detail);
        if (changes.Count > 0 || events.Count > 0 || first || services.Count > 0) Changed?.Invoke();
    }

    private DateTimeOffset Earliest(DateTimeOffset now)
    {
        var day = now - History;
        return _settings.EventsReadUntil is { } seen && seen < day ? (seen > now - LongestAbsence ? seen : now - LongestAbsence) : day;
    }

    private static List<ServiceReading> ReadServices(string[] names)
    {
        if (names.Length == 0) return [];
        var all = WindowsServices.All().ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        return [.. names.Select(n => all.TryGetValue(n, out var s) ? s : new ServiceReading(n, n, ServiceState.Missing))];
    }

    private static List<LogEvent> ReadEvents(DateTimeOffset after)
    {
        var ids = string.Join(" or ", EventRules.WarningIds.Select(i => $"EventID={i}"));
        var time = after.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture);
        var filter = $"*[System[(Level=1 or Level=2 or (Level=3 and ({ids}))) and TimeCreated[@SystemTime > '{time}']]]";
        List<LogEvent> events = [];
        foreach (var log in Logs)
        {
            using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, filter) { ReverseDirection = true });
            for (var i = 0; i < MaxEvents && reader.ReadEvent() is { } record; i++)
            {
                using (record)
                {
                    if (record.TimeCreated is not { } at || new DateTimeOffset(at) <= after) continue;
                    events.Add(new LogEvent(log, new DateTimeOffset(at), record.ProviderName ?? "", record.Id, record.Level ?? 2, Message(record)));
                }
            }
        }
        return events;
    }

    private static string Message(EventRecord record)
    {
        try
        {
            // Açıklama kaynağı kaldırılmış programlarda bulunamaz; o zaman kaydın kendi verisi gösterilir.
            var text = record.FormatDescription();
            if (string.IsNullOrWhiteSpace(text)) text = string.Join(" ", record.Properties.Select(p => p.Value).OfType<string>());
            return text.Length > 600 ? text[..600] + "…" : text;
        }
        catch (EventLogException)
        {
            return "";
        }
    }
}
