using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;

namespace YuzerAda.Core.Monitoring;

public enum ProbeKind { Ping, Tcp, Http }

/// <summary>Yoklanacak yer. Host yazıldığı gibidir (IPv6 köşeli ayraçsız); Port Ping'de 0'dır, Url yalnızca Http'de doludur.</summary>
public sealed record Endpoint(ProbeKind Kind, string Host, int Port, Uri? Url);

/// <summary>Kullanıcının yazdığı adresi çözer: "sunucu", "sunucu:3389", "[::1]:443", "https://site.com/yol".</summary>
public static class EndpointParser
{
    public static bool TryParse(string? text, [MaybeNullWhen(false)] out Endpoint endpoint)
    {
        endpoint = null;
        text = text?.Trim();
        // Denetim karakteri de elenir: int.TryParse sondaki '\0'ı yutar, Uri yoldakini %00 yapıp geçirir.
        if (string.IsNullOrEmpty(text) || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))) return false;

        var scheme = text.IndexOf("://", StringComparison.Ordinal);
        if (scheme < 0)
        {
            if (!TryHostPort(text, out var host, out var port)) return false;
            endpoint = new Endpoint(port == 0 ? ProbeKind.Ping : ProbeKind.Tcp, host, port, null);
            return true;
        }

        if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return false;
        // Sunucu kısmı çıplak adresle aynı kurallardan geçer; Uri tek başına "192.168.1.999"u da, 0 numaralı portu da kabul eder.
        var authority = text[(scheme + 3)..];
        var end = authority.IndexOfAny(['/', '?', '#']);
        if (!TryHostPort(end < 0 ? authority : authority[..end], out var urlHost, out _)) return false;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var url)) return false;
        endpoint = new Endpoint(ProbeKind.Http, urlHost, url.Port, url);
        return true;
    }

    /// <summary>"host", "host:port", "ipv6", "[ipv6]", "[ipv6]:port". Port yazılmadıysa 0 döner.</summary>
    private static bool TryHostPort(string text, out string host, out int port)
    {
        port = 0;
        var bracketed = text.StartsWith('[') && text.Contains(']');
        // Birden çok ':' varsa bu çıplak IPv6'dır ("fe80::1"), host:port değil.
        var cut = bracketed ? text.IndexOf(']') + 1 : text.Count(c => c == ':') == 1 ? text.IndexOf(':') : text.Length;
        host = bracketed ? text[1..(cut - 1)] : text[..cut];
        var rest = text.AsSpan(cut);
        if (!(bracketed || host.Contains(':') ? IsIPv6(host) : IsHostName(host))) return false;
        return rest.IsEmpty
            || (rest[0] == ':' && int.TryParse(rest[1..], NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535);
    }

    private static bool IsHostName(string host)
    {
        var labels = host.Split('.');
        if (!labels.All(l => l.Length > 0 && l[0] != '-' && l[^1] != '-' && l.All(c => char.IsLetterOrDigit(c) || c is '-' or '_')))
            return false;
        // Sayıyla biten ad bir alan adı olamaz; ya tam bir IPv4'tür ya da yazım hatası ("192.168.1", "10.0.0.300").
        if (!labels[^1].All(char.IsAsciiDigit)) return true;
        return labels.Length == 4 && labels.All(l =>
            (l.Length == 1 || l[0] != '0') && byte.TryParse(l, NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    private static bool IsIPv6(string host)
    {
        // Kapsam ("%12", "%eth0") arayüz adıdır; makineye göre değiştiği için IPAddress'e sorulmaz.
        var zone = host.IndexOf('%');
        var address = zone < 0 ? host : host[..zone];
        return (zone < 0 || (zone < host.Length - 1 && host.Skip(zone + 1).All(char.IsAsciiLetterOrDigit)))
            && address.Contains(':') && address.All(c => char.IsAsciiHexDigit(c) || c is ':' or '.')
            && IPAddress.TryParse(address, out _);
    }
}
