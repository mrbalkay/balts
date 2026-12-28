using System.Globalization;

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
    public static PortQuery? Ports(string? text) => Parse(text).Query;

    /// <summary>Ports neden null döndü; dönmediyse boş.</summary>
    public static string PortsError(string? text) => Parse(text).Error;

    private static (PortQuery? Query, string Error) Parse(string? text)
    {
        const string BadPorts = "Portlar anlaşılamadı. Örnek: sunucu:80,443";
        var words = (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || Target(words[0]) is not { } target) return (null, "Adres anlaşılamadı.");

        var ports = new SortedSet<int>();
        foreach (var part in words.Skip(1).Prepend(target.Ports ?? "").SelectMany(w => w.Split(',', StringSplitOptions.RemoveEmptyEntries)))
        {
            var ends = part.Split('-');
            if (ends.Length > 2 || !TryPort(ends[0], out var first) || !TryPort(ends[^1], out var last) || first > last) return (null, BadPorts);
            ports.UnionWith(Enumerable.Range(first, last - first + 1));
            if (ports.Count > MaxPorts) return (null, $"En çok {MaxPorts} port sınanabilir.");
        }
        if (ports.Count > 0) return (new(target.Host, [.. ports]), "");
        if (target.Ports is not null || words.Length > 1) return (null, BadPorts);   // "sunucu:" yarım kalmış, "sunucu ," port değil
        return (new(target.Host, SchemePorts.TryGetValue(target.Scheme ?? "", out var port) ? [port] : CommonPorts), "");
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
            if (close < 0 || text[1..close] is not { } address || !HostSyntax.IsIPv6(address)) return null;
            var tail = text[(close + 1)..];
            return tail.Length == 0 ? (scheme, address, null)
                : tail[0] == ':' ? (scheme, address, tail[1..])
                : null;
        }
        var colon = text.IndexOf(':');
        if (colon < 0) return HostSyntax.IsHostName(text) ? (scheme, text, null) : null;
        if (colon != text.LastIndexOf(':')) return HostSyntax.IsIPv6(text) ? (scheme, text, null) : null;
        return HostSyntax.IsHostName(text[..colon]) ? (scheme, text[..colon], text[(colon + 1)..]) : null;
    }

    private static readonly char[] PathStart = ['/', '\\', '?', '#'];
}
