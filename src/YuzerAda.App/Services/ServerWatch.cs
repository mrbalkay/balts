using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows.Threading;
using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>
/// Kullanıcının izlediği sunucuları arka planda yoklar. Yoklamalar iş parçacığı havuzunda yapılır;
/// pano (eşzamanlı kullanıma göre yazılmadı) ve olaylar yalnızca arayüz iş parçacığındadır.
/// </summary>
public sealed class ServerWatch : IDisposable
{
    private const int MaxParallel = 8;
    private const int MinIntervalSeconds = 10;
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(3); // Uygulama açılırken ağ beklenmesin.
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan FailureGap = TimeSpan.FromSeconds(8); // En kısa yoklama aralığından (10 sn) kısa olmalı.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    private readonly ToolSettings _settings;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _wake = new(0);
    // Aynı beklenmeyen hata her turda yeniden yazılıp günlüğü doldurmasın.
    private readonly ConcurrentDictionary<(string Address, Type Error), bool> _logged = new();
    private static readonly TimeSpan SaveInterval = TimeSpan.FromMinutes(5);
    private static readonly string HistoryFile = Path.Combine(Log.Folder, "gecmis.json");
    private readonly Lock _writing = new();
    private long _savedAt = Environment.TickCount64;
    private bool _started;
    private bool _disposed;

    public ServerWatch(ToolSettings settings)
    {
        _settings = settings;
        Board.Sync(settings.Monitors);
        History = LoadHistory();
        History.Keep(settings.Monitors.Select(m => m.Address));
    }

    /// <summary>Son 30 günün yoklamaları ve kesintileri. Yalnızca arayüz iş parçacığından kullanılır.</summary>
    public UptimeLog History { get; }

    /// <summary>Dışarı çıkan bir bağlantı var mı? Sanal makine programlarının ağ kartları kablo çekiliyken de açık görünür ama ağ geçitleri yoktur.</summary>
    private static bool HasRoute() => NetworkInterface.GetAllNetworkInterfaces().Any(n => n.OperationalStatus == OperationalStatus.Up
        && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
        && n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(System.Net.IPAddress.Any) && !g.Address.Equals(System.Net.IPAddress.IPv6Any)));

    private static bool IsLocal(string address) => address.Contains("127.0.0.1", StringComparison.Ordinal) || address.Contains("localhost", StringComparison.OrdinalIgnoreCase);

    private static UptimeLog LoadHistory()
    {
        try
        {
            return UptimeLog.Load(File.Exists(HistoryFile) ? File.ReadAllText(HistoryFile) : null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("Sunucu geçmişi okunamadı", e);
            return new UptimeLog();
        }
    }

    /// <summary>Yarım dosya kalmasın diye önce geçici dosyaya yazar.</summary>
    private void WriteHistory(string json)
    {
        try
        {
            lock (_writing)
            {
                Directory.CreateDirectory(Log.Folder);
                File.WriteAllText(HistoryFile + ".tmp", json);
                File.Move(HistoryFile + ".tmp", HistoryFile, overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("Sunucu geçmişi yazılamadı", e);
        }
    }

    /// <summary>Yalnızca arayüz iş parçacığından okunur.</summary>
    public MonitorBoard Board { get; } = new(TimeProvider.System, FailureGap);

    /// <summary>Liste eşlendi veya bir turun sonuçları işlendi.</summary>
    public event Action? Changed;

    /// <summary>Bir turda yanıt vermez olan ya da geri gelen adresler.</summary>
    public event Action<IReadOnlyList<MonitorEvent>>? Events;

    public void Start()
    {
        if (_started || _disposed) return;
        _started = true;
        var stop = _stop.Token;
        _ = Task.Run(() => RunAsync(stop));
    }

    /// <summary>İzleme listesi veya aralık değişince çağrılır.</summary>
    public void Sync()
    {
        if (_disposed) return;
        Board.Sync(_settings.Monitors);
        History.Keep(_settings.Monitors.Select(m => m.Address));
        Changed?.Invoke();
        Wake();
    }

    public void CheckNow() => Wake();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        WriteHistory(History.Save());
        _stop.Cancel();
        _stop.Dispose();
    }

    /// <summary>Yalnızca arayüz iş parçacığı uyandırır; sayaç 1'i geçmediği için art arda istekler tek tura iner.</summary>
    private void Wake()
    {
        if (!_disposed && _wake.CurrentCount == 0) _wake.Release();
    }

    private async Task RunAsync(CancellationToken stop)
    {
        try
        {
            await _wake.WaitAsync(FirstDelay, stop);
            while (true)
            {
                var wait = RetryDelay;
                try
                {
                    var (targets, interval) = await _dispatcher.InvokeAsync(Snapshot, DispatcherPriority.Normal, stop);
                    // Liste boşken döngü hiç uyanmaz; Sync veya CheckNow uyandırır.
                    wait = targets.Length == 0 ? Timeout.InfiniteTimeSpan : interval;
                    if (targets.Length > 0)
                    {
                        var results = new ProbeResult[targets.Length];
                        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxParallel, CancellationToken = stop };
                        await Parallel.ForEachAsync(Enumerable.Range(0, targets.Length), options,
                            async (i, ct) => results[i] = await ProbeAsync(targets[i].Address, ct));
                        await _dispatcher.InvokeAsync(() => Publish(targets, results), DispatcherPriority.Normal, stop);
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Bir dinleyicinin hatası izlemeyi durdurmasın; sonraki tur yine denenir.
                    Log.Error("Sunucu yoklama turu yarıda kaldı", e);
                }
                await _wake.WaitAsync(wait, stop);
            }
        }
        catch (OperationCanceledException)
        {
            // Dispose edildi ya da uygulama kapanıyor.
        }
    }

    /// <summary>Adres ayrıca alınır: hedef yerinde düzenlenebilir, yoklama ise başka iş parçacığında sürer.</summary>
    private ((MonitorTarget Target, string Address)[] Targets, TimeSpan Interval) Snapshot() =>
        ([.. Board.Entries.Select(e => (e.Target, e.Target.Address))],
            TimeSpan.FromSeconds(Math.Max(MinIntervalSeconds, _settings.MonitorIntervalSeconds)));

    private void Publish((MonitorTarget Target, string Address)[] targets, ProbeResult[] results)
    {
        if (_disposed) return;
        List<MonitorEvent> changes = [];
        // Bu bilgisayarın ağı yokken sunucuların durumu bilinmez; geçmişe kesinti yazılmaz.
        var online = HasRoute() || results.Where((r, i) => r.Ok && !IsLocal(targets[i].Address)).Any();
        var (now, gap) = (DateTimeOffset.UtcNow, TimeSpan.FromSeconds(Math.Max(MinIntervalSeconds, _settings.MonitorIntervalSeconds) * 3 + 60));
        for (var i = 0; i < targets.Length; i++)
        {
            var (target, address) = targets[i];
            // Yoklama sürerken adresi değiştirilmiş hedefin sonucu eski adrese aittir. Silinen hedefi pano kendisi yok sayar.
            if (target.Address != address) continue;
            if (Board.Report(target, results[i]) is { } change) changes.Add(change);
            if (online && Board.Entries.FirstOrDefault(e => ReferenceEquals(e.Target, target)) is { } entry) History.Add(entry, results[i], now, gap);
        }
        if (changes.Count > 0 || Environment.TickCount64 - _savedAt > SaveInterval.TotalMilliseconds)
        {
            _savedAt = Environment.TickCount64;
            var json = History.Save();
            _ = Task.Run(() => WriteHistory(json));
        }
        if (changes.Count > 0) Events?.Invoke(changes);
        Changed?.Invoke();
    }

    private async Task<ProbeResult> ProbeAsync(string address, CancellationToken stop)
    {
        if (!EndpointParser.TryParse(address, out var endpoint)) return new(false, TimeSpan.Zero, "adres anlaşılamadı");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(ProbeTimeout);
        var watch = Stopwatch.StartNew();
        string? error;
        try
        {
            error = endpoint.Kind switch
            {
                ProbeKind.Ping => await PingAsync(endpoint.Host, timeout.Token),
                ProbeKind.Tcp => await ConnectAsync(endpoint.Host, endpoint.Port, timeout.Token),
                _ => await GetAsync(endpoint.Url!, timeout.Token),
            };
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            error = "zaman aşımı";
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            error = Describe(e);
            if (error is null)
            {
                error = "yanıt yok";
                if (_logged.TryAdd((address, e.GetType()), true)) Log.Error($"Yoklanamadı: {address}", e);
            }
        }
        return new(error is null, watch.Elapsed, error);
    }

    /// <summary>Hata nedenini döndürür; yanıt geldiyse null.</summary>
    private static async Task<string?> PingAsync(string host, CancellationToken ct)
    {
        using var ping = new Ping();
        var reply = await ping.SendPingAsync(host, ProbeTimeout, cancellationToken: ct);
        return reply.Status switch
        {
            IPStatus.Success => null,
            IPStatus.TimedOut => "zaman aşımı",
            IPStatus.DestinationHostUnreachable or IPStatus.DestinationNetworkUnreachable or IPStatus.DestinationUnreachable => "ulaşılamıyor",
            _ => "yanıt yok",
        };
    }

    private static async Task<string?> ConnectAsync(string host, int port, CancellationToken ct)
    {
        using var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(host, port, ct);
        return null;
    }

    private static async Task<string?> GetAsync(Uri url, CancellationToken ct)
    {
        // Gövde okunmaz: soru yalnızca "yanıt veriyor mu"dur.
        using var response = await HttpProbe.Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        var code = (int)response.StatusCode;
        // Oturum isteyen sayfa (401, 403) da hizmetin ayakta olduğunu gösterir.
        return code is (>= 200 and < 400) or 401 or 403 ? null
            : code == 407 ? "vekil sunucu oturum istiyor" : $"HTTP {code}";
    }

    /// <summary>Ağ hatasının kısa nedeni; ağla ilgisi olmayan (beklenmeyen) hata için null.</summary>
    private static string? Describe(Exception e)
    {
        if (e is HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError }) return "TLS hatası";
        if (e is HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError }) return "ad çözülemedi";
        for (var inner = e; inner is not null; inner = inner.InnerException)
        {
            if (inner is not SocketException socket) continue;
            return socket.SocketErrorCode switch
            {
                SocketError.ConnectionRefused => "bağlantı reddedildi",
                SocketError.TimedOut => "zaman aşımı",
                SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => "ad çözülemedi",
                SocketError.HostUnreachable or SocketError.NetworkUnreachable or SocketError.NetworkDown => "ulaşılamıyor",
                _ => "bağlanılamadı",
            };
        }
        return e switch
        {
            HttpRequestException { HttpRequestError: HttpRequestError.InvalidResponse or HttpRequestError.ResponseEnded or HttpRequestError.HttpProtocolError } => "geçersiz yanıt",
            HttpRequestException { HttpRequestError: HttpRequestError.ProxyTunnelError } => "vekil sunucu ulaşamadı",
            HttpRequestException or PingException => "yanıt yok",
            _ => null,
        };
    }

    /// <summary>İlk HTTP yoklamasına kadar oluşturulmaz; yalnızca yoklama içindir.</summary>
    private static class HttpProbe
    {
        public static readonly HttpClient Client = new(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            MaxResponseDrainSize = 0, // Okunmayan gövde, bağlantı yeniden kullanılsın diye arkada indirilmesin.
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            // Her sertifika bilerek kabul edilir: bu aracın çalıştığı iç ağlarda kendinden imzalı ya da süresi geçmiş
            // sertifika olağandır. Yoklama kimlik bilgisi veya veri göndermez, yalnızca "yanıt veriyor mu" diye sorar;
            // sertifika sorunu kesinti gibi görünmemelidir. Bu istemci başka hiçbir iş için kullanılmamalıdır.
            SslOptions = { RemoteCertificateValidationCallback = (_, _, _, _) => true },
        })
        {
            Timeout = Timeout.InfiniteTimeSpan, // Süreyi her yoklamanın kendi iptal belirteci sınırlar.
        };
    }
}
