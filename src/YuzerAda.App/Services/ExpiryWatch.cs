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
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1); // Bir kısmı yanıt vermediyse.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(12);

    private readonly ToolSettings _settings;
    private readonly HttpClient _http;
    private readonly Action _save;
    private readonly DispatcherTimer _timer = new() { Interval = FirstDelay };
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<ExpiryTarget, ExpiryResult> _results = [];
    private string? _rdapList;
    private bool _again;

    public ExpiryWatch(ToolSettings settings, HttpClient http, Action save)
    {
        (_settings, _http, _save) = (settings, http, save);
        _timer.Tick += (_, _) => CheckNow();
    }

    public IReadOnlyList<ExpiryTarget> Targets => ExpiryTargets.Build(_settings);

    public bool IsBusy { get; private set; }

    /// <summary>Henüz denetlenmediyse null.</summary>
    public ExpiryResult? Result(ExpiryTarget target) => _results.GetValueOrDefault(target);

    public event Action? Changed;

    /// <summary>Bir sürenin bitişi yaklaştı ya da geçti.</summary>
    public event Action<string, string>? Alert;

    public void Start() => _timer.Start();

    public void Dispose()
    {
        _timer.Stop();
        _stop.Cancel();
    }

    /// <summary>Hepsini yeniden denetler. Denetim sürerken çağrılırsa bitince bir kez daha yapılır.</summary>
    public async void CheckNow()
    {
        if (_stop.IsCancellationRequested) return;
        _again = true;
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            while (_again && !_stop.IsCancellationRequested)
            {
                _again = false;
                await CheckAsync(Targets);
            }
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
            _timer.Interval = _results.Values.Any(r => r.CertificateError is not null || r.DomainError is not null) ? RetryInterval : Interval;
            Changed?.Invoke();
        }
    }

    private async Task CheckAsync(IReadOnlyList<ExpiryTarget> targets)
    {
        foreach (var gone in _results.Keys.Except(targets).ToList()) _results.Remove(gone);
        Changed?.Invoke();
        // Aynı alan adındaki adresler için kayıt kuruluşuna bir kez sorulur; kuruluşlar sık soranı engeller.
        Dictionary<string, Task<(DateTimeOffset? At, string? Error)>> domains = [];
        foreach (var target in targets)
        {
            var certificate = Task.Run(() => CertificateAsync(target, _stop.Token));
            Task<(DateTimeOffset? At, string? Error)>? domain = null;
            if (target.Domain is { } name && !domains.TryGetValue(name, out domain)) domains[name] = domain = Task.Run(() => DomainAsync(name, _stop.Token));
            var (cert, certError) = await certificate;
            var (at, error) = domain is null ? (null, null) : await domain;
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
        var news = ExpiryRules.Announce(dates, _settings.ExpiryAlerts, DateTimeOffset.Now);
        if (news.Count == 0) return;
        _save();
        foreach (var (title, detail) in news) Alert?.Invoke(title, detail);
    }

    private static async Task<(DateTimeOffset? At, string? Error)> CertificateAsync(ExpiryTarget target, CancellationToken stop)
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
            if (tls.RemoteCertificate is not { } certificate) return (null, "sertifika yok");
            using var full = new System.Security.Cryptography.X509Certificates.X509Certificate2(certificate);
            return (new DateTimeOffset(full.NotAfter), null);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return (null, "yanıt vermedi"); }
        catch (SocketException e) { return (null, e.SocketErrorCode is SocketError.HostNotFound or SocketError.NoData ? "ad çözülemedi" : "bağlanılamadı"); }
        catch (Exception e) when (e is AuthenticationException or IOException) { return (null, "okunamadı"); }
    }

    private async Task<(DateTimeOffset? At, string? Error)> DomainAsync(string domain, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(Limit * 2);
        try
        {
            _rdapList ??= await _http.GetStringAsync(RdapList, limit.Token);
            if (DomainRecords.RdapUrl(_rdapList, domain) is { } url)
            {
                using var response = await _http.GetAsync(url, limit.Token);
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return (null, "kayıtlı değil");
                if (response.IsSuccessStatusCode && DomainRecords.RdapExpiry(await response.Content.ReadAsStringAsync(limit.Token)) is { } at) return (at, null);
            }
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return (null, "yanıt vermedi"); }
        catch (HttpRequestException) { /* WHOIS denenir. */ }

        try
        {
            var server = DomainRecords.WhoisServer(await WhoisAsync(RootWhois, domain[(domain.LastIndexOf('.') + 1)..], limit.Token));
            if (server is null) return (null, "sorgulanamıyor");
            return DomainRecords.WhoisExpiry(await WhoisAsync(server, domain, limit.Token)) is { } at ? (at, null) : (null, "tarihi açıklanmıyor");
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return (null, "yanıt vermedi"); }
        catch (Exception e) when (e is SocketException or IOException) { return (null, "sorgulanamadı (43. port)"); }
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
