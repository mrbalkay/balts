using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Windows.Threading;
using YuzerAda.Core.Expiry;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>
/// SSL sertifikalarının ve alan adlarının bitişini günde iki kez denetler. Sertifika sunucunun kendisinden okunur;
/// alan adı kayıt kuruluşuna (RDAP, yoksa WHOIS) sorulur.
/// </summary>
public sealed class ExpiryWatch : IDisposable
{
    private const string RdapList = "https://data.iana.org/rdap/dns.json";
    private const string RootWhois = "whois.iana.org";
    private const int MaxAnswer = 256 * 1024;
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(12);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1); // Bir kısmı yanıt vermediyse yalnızca onlar için.
    private const int MaxRetries = 3;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(12);

    private readonly ToolSettings _settings;
    private readonly HttpClient _http;
    private readonly Action _save;
    private readonly DispatcherTimer _timer = new() { Interval = FirstDelay };
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<ExpiryTarget, ExpiryResult> _results = [];
    private string? _rdapList;
    private readonly HashSet<ExpiryTarget> _failed = []; // Geçici bir nedenle öğrenilemeyenler.
    private int _retries;
    private bool _again;

    public ExpiryWatch(ToolSettings settings, HttpClient http, Action save)
    {
        (_settings, _http, _save) = (settings, http, save);
        _timer.Tick += (_, _) => Check(onlyFailed: _retries > 0);
    }

    public IReadOnlyList<ExpiryTarget> Targets => ExpiryTargets.Build(_settings);

    public bool IsBusy { get; private set; }

    /// <summary>Henüz denetlenmediyse null.</summary>
    public ExpiryResult? Result(ExpiryTarget target) => _results.GetValueOrDefault(target);

    public event Action? Changed;

    /// <summary>
    /// Bir sürenin bitişi yaklaştı ya da geçti: başlık, ayrıntı ve kullanıcı görünce çağrılacak eylem. Çağrılana kadar
    /// söylendi sayılmaz; uygulama yeniden açılınca bir daha haber verilir.
    /// </summary>
    public event Action<string, string, Action>? Alert;

    /// <summary>Önceki haber eskidi: süre yenilendi, adres kaldırıldı ya da güncel hâli birazdan gelecek.</summary>
    public event Action? Withdrawn;

    public void Start() => _timer.Start();

    public void Dispose()
    {
        _timer.Stop();
        _stop.Cancel();
    }

    /// <summary>Hepsini yeniden denetler. Denetim sürerken çağrılırsa bitince bir kez daha yapılır.</summary>
    public void CheckNow() => Check(onlyFailed: false);

    private async void Check(bool onlyFailed)
    {
        if (_stop.IsCancellationRequested) return;
        _again = true;
        if (IsBusy) return;
        IsBusy = true;
        _timer.Stop(); // Uzun süren denetimin içinde yeniden çalışıp onu bitmez kılmasın.
        try
        {
            while (_again && !_stop.IsCancellationRequested)
            {
                _again = false;
                await CheckAsync(onlyFailed);
                onlyFailed = false;
            }
            // Hiç yanıt alınamayan adres (kapalı 43. port gibi) sonsuza dek her saat denenmesin.
            _retries = _failed.Count > 0 && _retries < MaxRetries ? _retries + 1 : 0;
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor.
        }
        catch (Exception e)
        {
            Log.Error("Süreler denetlenemedi", e);
        }
        finally
        {
            IsBusy = false;
            _timer.Interval = _retries > 0 ? RetryInterval : Interval;
            if (!_stop.IsCancellationRequested) _timer.Start();
            Changed?.Invoke();
        }
    }

    private async Task CheckAsync(bool onlyFailed)
    {
        var targets = Targets;
        _failed.IntersectWith(targets);
        foreach (var gone in _results.Keys.Except(targets).ToList()) _results.Remove(gone);
        Changed?.Invoke();
        // Aynı alan adındaki adresler için kayıt kuruluşuna bir kez sorulur; kuruluşlar sık soranı engeller.
        Dictionary<string, Task<Answer>> domains = [];
        foreach (var target in onlyFailed ? [.. _failed] : targets)
        {
            var certificate = Task.Run(() => CertificateAsync(target, _stop.Token));
            Task<Answer>? domain = null;
            if (target.Domain is { } name && !domains.TryGetValue(name, out domain)) domains[name] = domain = Task.Run(() => DomainAsync(name, _stop.Token));
            var (cert, certError, certRetry) = await certificate;
            var (at, error, domainRetry) = domain is null ? new Answer(null, null) : await domain;
            if (certRetry || domainRetry) _failed.Add(target);
            else _failed.Remove(target);
            // Bu kez öğrenilemeyen tarih, öğrenilmiş olanı silmez.
            var old = _results.GetValueOrDefault(target);
            _results[target] = new ExpiryResult(cert ?? old?.Certificate, cert is null && old?.Certificate is not null ? null : certError,
                at ?? old?.Domain, at is null && old?.Domain is not null ? null : error);
            Changed?.Invoke();
        }

        var dates = _results.SelectMany(r => new ExpiryDate?[]
        {
            r.Value.Certificate is { } c ? new(ExpiryKind.Certificate, r.Key.Name, c) : null,
            r.Value.Domain is { } d ? new(ExpiryKind.Domain, r.Key.Domain!, d) : null,
        }).OfType<ExpiryDate>().Distinct();
        // Görülmemiş haber her denetimde güncel gün sayısıyla yeniden kurulur; adada hep tek haber bekler.
        var told = new Dictionary<string, int>(_settings.ExpiryAlerts);
        var news = ExpiryRules.Announce(dates, told, DateTimeOffset.Now);
        Withdrawn?.Invoke();
        foreach (var (title, detail) in news)
        {
            Alert?.Invoke(title, detail, () =>
            {
                _settings.ExpiryAlerts = told;
                _save();
            });
        }
    }

    /// <param name="Retry">Neden geçici olabilir; yeniden denemeye değer.</param>
    private sealed record Answer(DateTimeOffset? At, string? Error, bool Retry = false);

    private static async Task<Answer> CertificateAsync(ExpiryTarget target, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(Limit);
        try
        {
            var host = target.Host.Trim('[', ']');
            using var client = new TcpClient();
            await client.ConnectAsync(host, target.Port, limit.Token);
            // Yalnızca bitiş tarihi okunur ve bağlantı kapatılır; süresi geçmiş ya da kendinden imzalı sertifika da okunabilmelidir.
            await using var tls = new SslStream(client.GetStream(), false, (_, _, _, _) => true);
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, limit.Token);
            if (tls.RemoteCertificate is not { } certificate) return new(null, "sertifika yok");
            using var full = new System.Security.Cryptography.X509Certificates.X509Certificate2(certificate);
            return new(new DateTimeOffset(full.NotAfter), null);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return new(null, "yanıt vermedi", true); }
        catch (SocketException e) { return new(null, e.SocketErrorCode is SocketError.HostNotFound or SocketError.NoData ? "ad çözülemedi" : "bağlanılamadı", true); }
        catch (Exception e) when (e is AuthenticationException or IOException) { return new(null, "okunamadı", true); }
    }

    private async Task<Answer> DomainAsync(string domain, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(Limit * 2);
        var rdapFailed = false;
        try
        {
            _rdapList ??= await _http.GetStringAsync(RdapList, limit.Token);
            if (DomainRecords.RdapUrl(_rdapList, domain) is { } url)
            {
                using var response = await _http.GetAsync(url, limit.Token);
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return new(null, "kayıtlı değil");
                rdapFailed = !response.IsSuccessStatusCode;
                if (response.IsSuccessStatusCode && DomainRecords.RdapExpiry(await response.Content.ReadAsStringAsync(limit.Token)) is { } at) return new(at, null);
            }
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return new(null, "yanıt vermedi", true); }
        catch (HttpRequestException) { rdapFailed = true; /* WHOIS denenir. */ }

        try
        {
            var server = DomainRecords.WhoisServer(await WhoisAsync(RootWhois, domain[(domain.LastIndexOf('.') + 1)..], limit.Token));
            if (server is null) return new(null, "sorgulanamıyor", rdapFailed);
            return DomainRecords.WhoisExpiry(await WhoisAsync(server, domain, limit.Token)) is { } at ? new(at, null) : new(null, "tarihi açıklanmıyor", rdapFailed);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return new(null, "yanıt vermedi", true); }
        catch (Exception e) when (e is SocketException or IOException) { return new(null, "sorgulanamadı (43. port)", true); }
    }

    private static async Task<string> WhoisAsync(string server, string query, CancellationToken ct)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(server, 43, ct);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(query + "\r\n"), ct);
        using var answer = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while (answer.Length < MaxAnswer && (read = await stream.ReadAsync(buffer, ct)) > 0) answer.Write(buffer, 0, read);
        return Encoding.UTF8.GetString(answer.ToArray());
    }
}
