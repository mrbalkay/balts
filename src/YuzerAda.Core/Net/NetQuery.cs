using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace YuzerAda.Core.Net;

/// <summary>Sınanacak ana makine ve portlar; portlar tekrarsız ve küçükten büyüğe sıralıdır.</summary>
public sealed record PortQuery(string Host, IReadOnlyList<int> Ports);

/// <summary>Kullanıcının ağ araçlarına yazdığı metni çözer; ağa çıkmaz.</summary>
public static class NetQuery
{
    /// <summary>Port yazılmadığında sınananlar.</summary>
    public static readonly IReadOnlyList<int> CommonPorts = [21, 22, 25, 53, 80, 135, 139, 443, 445, 1433, 3306, 3389, 5985, 8080];

    /// <summary>
    /// Ping, çözümleme ve iz sürme için ana makine; metin kullanılamıyorsa null.
    /// Yapıştırılan adresin (URL, "\\sunucu\paylaşım", "kullanıcı@sunucu", "sunucu:port") yalnızca ana makinesi alınır.
    /// </summary>
    public static string? Host(string? text)
    {
        text = text?.Trim() ?? "";
        if (text.Any(char.IsWhiteSpace) || Target(text) is not { } target) return null;
        // Port kullanılmaz ama yazıldıysa rakam olmalıdır; "sunucu:abc" yazım hatasıdır.
        return target.Ports is null || target.Ports is [_, ..] && target.Ports.All(char.IsAsciiDigit) ? target.Host : null;
    }

    /// <summary>
    /// Port sınaması için ana makine ve portlar: "sunucu", "sunucu:443", "sunucu:80,443", "sunucu 22,80-82" veya URL.
    /// Hatalı tek bir parça bile metnin tamamını geçersiz kılar.
    /// </summary>
    public static PortQuery? Ports(string? text)
    {
        var words = (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || Target(words[0]) is not { } target) return null;

        var ports = new SortedSet<int>();
        foreach (var part in words.Skip(1).Prepend(target.Ports ?? "").SelectMany(w => w.Split(',', StringSplitOptions.RemoveEmptyEntries)))
        {
            var ends = part.Split('-');
            if (ends.Length > 2 || !TryPort(ends[0], out var first) || !TryPort(ends[^1], out var last) || first > last) return null;
            ports.UnionWith(Enumerable.Range(first, last - first + 1));
            if (ports.Count > MaxPorts) return null;
        }
        if (ports.Count > 0) return new(target.Host, [.. ports]);
        if (target.Ports is not null || words.Length > 1) return null;   // "sunucu:" yarım kalmış, "sunucu ," port değil
        return new(target.Host, SchemePorts.TryGetValue(target.Scheme ?? "", out var port) ? [port] : CommonPorts);
    }

    /// <summary>Yaygın portun hizmet adı; bilinmiyorsa boş metin.</summary>
    public static string PortName(int port) => port switch
    {
        21 => "FTP",
        22 => "SSH",
        25 => "SMTP",
        53 => "DNS",
        80 => "HTTP",
        135 => "RPC",
        139 => "NetBIOS",
        443 => "HTTPS",
        445 => "SMB",
        1433 => "SQL Server",
        3306 => "MySQL",
        3389 => "RDP",
        5985 => "WinRM",
        8080 => "HTTP (8080)",
        _ => "",
    };

    private const int MaxPorts = 64;

    /// <summary>Port yazılmamış URL'de şemanın kendi portu sınanır.</summary>
    private static readonly Dictionary<string, int> SchemePorts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["http"] = 80, ["https"] = 443, ["ftp"] = 21, ["ssh"] = 22,
    };

    /// <summary>Yalnızca ASCII rakam; int.TryParse sondaki NUL karakterlerini görmezden gelir.</summary>
    private static bool TryPort(string text, out int port) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port) && text.All(char.IsAsciiDigit) && port is >= 1 and <= 65535;

    /// <summary>Boşluksuz metni şemaya, ana makineye ve iki noktadan sonra yazılan port kısmına ayırır.</summary>
    private static (string? Scheme, string Host, string? Ports)? Target(string text)
    {
        if (text.StartsWith(@"\\", StringComparison.Ordinal)) text = text[2..];

        string? scheme = null;
        var end = text.IndexOfAny(PathStart);
        if (end > 0 && text.AsSpan(end - 1).StartsWith("://"))
        {
            scheme = text[..(end - 1)];
            if (!char.IsAsciiLetter(scheme.FirstOrDefault()) || !scheme.All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '-' or '.')) return null;
            text = text[(end + 2)..];
            end = text.IndexOfAny(PathStart);
        }
        if (end >= 0) text = text[..end];
        text = text[(text.LastIndexOf('@') + 1)..];

        // IPv6 adresi port taşıyacaksa köşeli ayraç ister; ayraçsız birden çok iki nokta adresin kendisidir.
        if (text.StartsWith('['))
        {
            var close = text.IndexOf(']');
            if (close < 0 || text[1..close] is not { } address || !IsIPv6(address)) return null;
            var tail = text[(close + 1)..];
            return tail.Length == 0 ? (scheme, address, null)
                : tail[0] == ':' ? (scheme, address, tail[1..])
                : null;
        }
        var colon = text.IndexOf(':');
        if (colon < 0) return IsHostName(text) ? (scheme, text, null) : null;
        if (colon != text.LastIndexOf(':')) return IsIPv6(text) ? (scheme, text, null) : null;
        return IsHostName(text[..colon]) ? (scheme, text[..colon], text[(colon + 1)..]) : null;
    }

    private static readonly char[] PathStart = ['/', '\\', '?', '#'];

    /// <summary>
    /// IPAddress '%' sonrasına ne yazılırsa kabul eder ("fe80::1%;calc");
    /// bölge kimliği burada ASCII harf ve rakamla sınırlanır ("%12", "%eth0").
    /// </summary>
    private static bool IsIPv6(string text)
    {
        var percent = text.IndexOf('%');
        return (percent < 0 || text[(percent + 1)..] is [_, ..] zone && zone.All(char.IsAsciiLetterOrDigit))
            && IPAddress.TryParse(text, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6;
    }

    /// <summary>
    /// Etiketler harf, harfe birleşen işaret (ayrışık yazılmış "ü"), rakam, '-' ve '_' içerir; '-' ile başlamaz ve bitmez.
    /// Son etiketi sayı olan ad IP adresidir ve dört parçalı, sıfırla başlamayan 0..255 biçiminde olmalıdır.
    /// </summary>
    private static bool IsHostName(string host)
    {
        var labels = host.Split('.');
        return host.Length <= 253
            && labels.All(l => l.Length > 0 && l[0] != '-' && l[^1] != '-' && l.All(IsLabelChar))
            && (!labels[^1].All(char.IsAsciiDigit)
                || labels.Length == 4 && labels.All(l => l.Length <= 3 && l.All(char.IsAsciiDigit) && (l.Length == 1 || l[0] != '0') && int.Parse(l, CultureInfo.InvariantCulture) <= 255));
    }

    private static bool IsLabelChar(char c) =>
        char.IsLetterOrDigit(c) || c is '-' or '_'
        || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
}
