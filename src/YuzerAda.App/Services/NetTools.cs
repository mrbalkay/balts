using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using YuzerAda.Core.Net;

namespace YuzerAda.App.Services;

/// <summary>
/// "Ağ" bölümünün tek seferlik araçları. Ağ hataları raporun parçasıdır; dışarıya yalnızca iptal çıkar.
/// ExternalIpAsync dışında hiçbiri kullanıcının yazdığı adresten başka bir yere bağlanmaz.
/// </summary>
internal static class NetTools
{
    private const int Echoes = 4;
    private const int MaxHops = 30;
    private const int MaxParallelPorts = 16;
    private const int AccessDenied = 5;
    private static readonly TimeSpan EchoTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan EchoGap = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan DnsTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ExternalTimeout = TimeSpan.FromSeconds(5);

    public static async Task<string> PingAsync(string host, CancellationToken ct)
    {
        IPAddress? address = null;
        List<long?> replies = [];
        try
        {
            // Ad bir kez çözülür ve adrese ping atılır; rapor hangi adresin yanıt verdiğini gösterir.
            address = await ResolveAsync(host, ct);
            using var ping = new Ping();
            for (var i = 0; i < Echoes; i++)
            {
                if (i > 0) await Task.Delay(EchoGap, ct);
                var reply = await ping.SendPingAsync(address, EchoTimeout, cancellationToken: ct);
                replies.Add(reply.Status == IPStatus.Success ? reply.RoundtripTime : null);
            }
        }
        catch (Exception e) when (Describe(e) is { } reason)
        {
            return $"{NetReport.Ping(host, address?.ToString(), [])}\n{reason}";
        }
        return NetReport.Ping(host, address.ToString(), replies);
    }

    public static async Task<string> DnsAsync(string host, CancellationToken ct)
    {
        try
        {
            var entry = await WithTimeout(t => Dns.GetHostEntryAsync(host, t), DnsTimeout, ct);
            var literal = IPAddress.TryParse(host, out var asked) ? asked : null;
            // IP yazıldıysa aranan addır; adresin kendisini yinelemek bilgi vermez.
            var addresses = entry.AddressList.Where(a => !a.Equals(literal))
                .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).Select(a => a.ToString()).ToList();
            // Ad yazıldıysa asıl ad yalnızca farklıysa gösterilir (CNAME hedefi, kısa adın tam adı).
            var names = new[] { entry.HostName }.Concat(entry.Aliases)
                .Where(n => !string.IsNullOrEmpty(n) && !n.TrimEnd('.').Equals(host.TrimEnd('.'), StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return NetReport.Dns(host, addresses, names);
        }
        catch (Exception e) when (Describe(e) is { } reason)
        {
            return $"{host}\n{reason}";
        }
    }

    public static async Task<string> PortsAsync(PortQuery query, CancellationToken ct)
    {
        IPAddress address;
        try
        {
            address = await ResolveAsync(query.Host, ct);
        }
        catch (Exception e) when (Describe(e) is { } reason)
        {
            return $"{query.Host}\n{reason}";
        }

        // Bütün portlar aynı adreste sınanır; satırlar port sırasıyla yazılır.
        var lines = new string[query.Ports.Count];
        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxParallelPorts, CancellationToken = ct };
        await Parallel.ForEachAsync(Enumerable.Range(0, lines.Length), options,
            async (i, stop) => lines[i] = await PortAsync(address, query.Ports[i], stop));
        return $"{NetReport.Ping(query.Host, address.ToString(), [])}\n{string.Join('\n', lines)}";
    }

    /// <summary>Her atlamayı geldikçe, çağıranın bağlamında (arayüz iş parçacığı) <paramref name="line"/> ile bildirir.</summary>
    public static async Task TraceAsync(string host, Action<string> line, CancellationToken ct)
    {
        try
        {
            var address = await ResolveAsync(host, ct);
            line(NetReport.Ping(host, address.ToString(), []));
            using var ping = new Ping();
            for (var ttl = 1; ttl <= MaxHops; ttl++)
            {
                var (reply, ms) = await EchoAsync(ping, address, ttl, ct);
                // Windows yanıt gelmeyince de adres döndürür (0.0.0.0); yalnızca gerçekten yanıt verenin adresi yazılır.
                var answered = reply.Status is IPStatus.Success or IPStatus.TtlExpired or IPStatus.TimeExceeded;
                // Yol üstündeki biri "oraya gidilmiyor" dediyse sonraki atlamalar da aynı yanıtı verir; tracert gibi burada durulur.
                if (reply.Status is IPStatus.DestinationHostUnreachable or IPStatus.DestinationNetworkUnreachable or IPStatus.DestinationUnreachable
                    or IPStatus.DestinationProhibited or IPStatus.DestinationPortUnreachable)
                {
                    line($"{NetReport.Hop(ttl, reply.Address?.ToString() ?? "?", null)}  hedefe ulaşılamıyor");
                    return;
                }
                // Ağ bağlı değilken Windows beklemeden "genel hata" döndürür ve bunu her atlamada yineler;
                // bir anda 30 satır "zaman aşımı" yazmak yerine burada durulur.
                if (!answered && reply.Status != IPStatus.TimedOut)
                {
                    line($"{ttl,2}  *  gönderilemedi");
                    return;
                }
                line(NetReport.Hop(ttl, answered ? reply.Address?.ToString() : null, answered ? ms : null));
                if (reply.Status == IPStatus.Success) return;
            }
        }
        catch (Exception e) when (Describe(e) is { } reason)
        {
            line(reason);
        }
    }

    public static string LocalInfo()
    {
        try
        {
            var adapters = Adapters().Select(NetReport.Adapter).ToList();
            return $"Bilgisayar: {Environment.MachineName}\n\n"
                + (adapters.Count == 0 ? "Etkin ağ bağlantısı yok" : string.Join("\n\n", adapters));
        }
        catch (NetworkInformationException e)
        {
            return $"Ağ bilgisi okunamadı: {e.Message}";
        }
    }

    /// <summary>İnternete çıkan (ağ geçidi olan) bağdaştırıcının IPv4 adresi; yoksa ilk IPv4 adresi.</summary>
    public static string? PrimaryAddress()
    {
        try
        {
            var adapters = Adapters().ToList();
            return (adapters.FirstOrDefault(a => a.Gateway is not null) ?? adapters.FirstOrDefault())?.Address;
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Bu özellikte üçüncü tarafa giden tek istek; yalnızca kullanıcı düğmesine basınca çağrılmalıdır.
    /// Adresi döndürür ya da hata fırlatır (HttpRequestException, TimeoutException, InvalidDataException).
    /// </summary>
    public static async Task<string> ExternalIpAsync(HttpClient http, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ExternalTimeout);
        try
        {
            using var response = await http.GetAsync("https://api.ipify.org", HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            // Araya giren bir giriş sayfası (otel, misafir ağı) uzun bir HTML döndürebilir; adres kadarı okunur.
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[64];
            var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, timeout.Token);
            var text = Encoding.ASCII.GetString(buffer, 0, read).Trim();
            // IPAddress "12" gibi kısaltmaları da kabul eder; IPv4 yazıldığı gibi geri okunabilmelidir.
            if (!IPAddress.TryParse(text, out var address) || (address.AddressFamily == AddressFamily.InterNetwork && address.ToString() != text))
                throw new InvalidDataException("Yanıt bir IP adresi değil.");
            return address.ToString();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException();
        }
    }

    private static async Task<IPAddress> ResolveAsync(string host, CancellationToken ct)
    {
        if (IPAddress.TryParse(host, out var literal)) return literal;
        var addresses = await WithTimeout(t => Dns.GetHostAddressesAsync(host, t), DnsTimeout, ct);
        // IPv4 öne alınır: yerel adlar çoğu zaman önce bağlantıya özel IPv6 adresine çözülür, yönetici ise IPv4'ü tanır.
        return addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses.FirstOrDefault()
            ?? throw new SocketException((int)SocketError.HostNotFound);
    }

    private static async Task<string> PortAsync(IPAddress address, int port, CancellationToken stop)
    {
        using var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(EchoTimeout);
        var watch = Stopwatch.StartNew();
        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, port), timeout.Token);
            return NetReport.Port(port, true, watch.ElapsedMilliseconds);
        }
        catch (Exception e) when (e is SocketException || (e is OperationCanceledException && !stop.IsCancellationRequested))
        {
            return NetReport.Port(port, false, 0);
        }
    }

    /// <summary>
    /// Windows, ara atlamanın yanıtında süre vermez (yalnızca hedefinkinde); o yüzden süre burada ölçülür.
    /// Ölçüme arayüz iş parçacığının kuyruğu karışmasın diye bekleme çağıranın bağlamına dönmez.
    /// </summary>
    private static async Task<(PingReply Reply, long Ms)> EchoAsync(Ping ping, IPAddress address, int ttl, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var reply = await ping.SendPingAsync(address, EchoTimeout, options: new PingOptions(ttl, true), cancellationToken: ct).ConfigureAwait(false);
        return (reply, reply.Status == IPStatus.Success ? reply.RoundtripTime : watch.ElapsedMilliseconds);
    }

    private static async Task<T> WithTimeout<T>(Func<CancellationToken, Task<T>> work, TimeSpan limit, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(limit);
        try
        {
            // Bazı ad çözümlemeleri belirteci dinlemez; süre dolunca beklemek bırakılır.
            return await work(timeout.Token).WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException();
        }
    }

    /// <summary>Açık, geri döngü ve tünel olmayan, IPv4 adresi bulunan bağdaştırıcılar.</summary>
    private static IEnumerable<AdapterInfo> Adapters()
    {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up
                || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var ip = nic.GetIPProperties();
            var v4 = ip.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
            if (v4 is null) continue;
            var gateway = ip.GatewayAddresses.Select(g => g.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            // Windows, IPv6 DNS'i olmayan bağdaştırıcıya fec0:0:0:ffff::1 gibi yer tutucular yazar; onlar gösterilmez.
            var dns = ip.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork || !a.IsIPv6SiteLocal)
                .Select(a => a.ToString()).ToList();
            var mac = nic.GetPhysicalAddress().GetAddressBytes();
            yield return new AdapterInfo(nic.Name, v4.Address.ToString(), v4.PrefixLength, gateway?.ToString(), dns,
                mac.Length == 0 ? null : BitConverter.ToString(mac));
        }
    }

    /// <summary>Ağ hatasının kısa açıklaması; ağla ilgisi olmayan (beklenmeyen) hata için null.</summary>
    private static string? Describe(Exception e)
    {
        for (var inner = e; inner is not null; inner = inner.InnerException)
        {
            switch (inner)
            {
                case SocketException socket:
                    return socket.SocketErrorCode switch
                    {
                        SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => "Ad çözülemedi",
                        SocketError.AccessDenied => "İzin verilmedi",
                        SocketError.NetworkDown or SocketError.NetworkUnreachable or SocketError.HostUnreachable => "Ağa ulaşılamıyor",
                        _ => $"Ağ hatası: {socket.Message}",
                    };
                case Win32Exception { NativeErrorCode: AccessDenied } or UnauthorizedAccessException:
                    return "İzin verilmedi";
            }
        }
        return e switch
        {
            TimeoutException => "Zaman aşımı",
            PingException => "Ping gönderilemedi",
            _ => null,
        };
    }
}
