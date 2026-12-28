using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace YuzerAda.Core.Net;

/// <summary>Ana makine yazım kuralları; izleme ile ağ araçları aynı kuralı kullanır.</summary>
internal static class HostSyntax
{
    /// <summary>
    /// Etiketler harf, harfe birleşen işaret (ayrışık yazılmış "ü"), rakam, '-' ve '_' içerir; '-' ile başlamaz ve bitmez.
    /// Sonda tek nokta olabilir: DNS sonek aramasını kapatır ("sunucu.sirket.local.").
    /// Son etiketi sayı olan ad IP adresidir ve dört parçalı, sıfırla başlamayan 0..255 biçiminde olmalıdır.
    /// </summary>
    public static bool IsHostName(string host)
    {
        if (host.Length > 253) return false;
        var rooted = host.EndsWith('.');
        var labels = (rooted ? host[..^1] : host).Split('.');
        if (!labels.All(l => l.Length > 0 && l[0] != '-' && l[^1] != '-' && l.All(IsLabelChar))) return false;
        if (!labels[^1].All(char.IsAsciiDigit)) return true;
        return !rooted && labels.Length == 4 && labels.All(l =>
            (l.Length == 1 || l[0] != '0') && l.All(char.IsAsciiDigit) && byte.TryParse(l, NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    /// <summary>
    /// Bölge kimliği ("%12", "%eth0") arayüz adıdır; makineye göre değiştiği için IPAddress'e sorulmaz,
    /// yalnızca ASCII harf ve rakam olabilir (IPAddress "fe80::1%;calc" yazısını da kabul eder).
    /// </summary>
    public static bool IsIPv6(string text)
    {
        var percent = text.IndexOf('%');
        var address = percent < 0 ? text : text[..percent];
        return (percent < 0 || text[(percent + 1)..] is [_, ..] zone && zone.All(char.IsAsciiLetterOrDigit))
            && address.Contains(':') && address.All(c => char.IsAsciiHexDigit(c) || c is ':' or '.')
            && IPAddress.TryParse(address, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6;
    }

    private static bool IsLabelChar(char c) =>
        char.IsLetterOrDigit(c) || c is '-' or '_'
        || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
}
