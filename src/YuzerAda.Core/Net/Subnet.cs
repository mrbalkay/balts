using System.Globalization;
using System.Net;
using System.Net.Sockets;
using YuzerAda.Core.Display;

namespace YuzerAda.Core.Net;

/// <summary>IPv4 alt ağ hesabı.</summary>
public sealed record Subnet(uint Address, int Prefix)
{
    private uint Mask => Prefix == 0 ? 0 : uint.MaxValue << (32 - Prefix);
    public uint Network => Address & Mask;
    public uint Broadcast => Network | ~Mask;

    /// <summary>/31 uçtan uca bağlantıdır, /32 tek adrestir; ikisinde de ağ ve yayın adresi ayrılmaz.</summary>
    public long Hosts => Prefix >= 31 ? 1L << (32 - Prefix) : (1L << (32 - Prefix)) - 2;

    private uint First => Prefix >= 31 ? Network : Network + 1;
    private uint Last => Prefix >= 31 ? Broadcast : Broadcast - 1;

    /// <summary>"10.0.0.5/24", "10.0.0.5 255.255.255.0" ya da "10.0.0.5" (/24 sayılır).</summary>
    public static Subnet? Parse(string? text)
    {
        var parts = (text ?? "").Split([' ', '/', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 1 or > 2 || Ip(parts[0]) is not { } address) return null;
        if (parts.Length == 1) return new(address, 24);
        if (int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix)) return prefix <= 32 ? new(address, prefix) : null;
        if (Ip(parts[1]) is not { } mask) return null;
        // Maskede birler baştadır; arada boşluk olan yazım maske değildir.
        var ones = uint.PopCount(mask);
        return mask == (ones == 0 ? 0 : uint.MaxValue << (32 - (int)ones)) ? new(address, (int)ones) : null;
    }

    public string Describe()
    {
        var kind = Kind();
        return string.Join('\n',
            $"Ağ:        {Text(Network)}/{Prefix}",
            $"Maske:     {Text(Mask)}",
            $"Ters maske: {Text(~Mask)}",
            Prefix == 32 ? $"Adres:     {Text(First)}" : $"Aralık:    {Text(First)} – {Text(Last)}",
            Prefix >= 31 ? "Yayın:     yok" : $"Yayın:     {Text(Broadcast)}",
            string.Create(Format.Turkish, $"Cihaz:     {Hosts:N0}"),
            $"Tür:       {kind}");
    }

    private string Kind()
    {
        bool In(string network, int prefix) => (Address & (uint.MaxValue << (32 - prefix))) == Ip(network);
        return In("10.0.0.0", 8) || In("172.16.0.0", 12) || In("192.168.0.0", 16) ? "özel ağ"
            : In("127.0.0.0", 8) ? "bu bilgisayar"
            : In("169.254.0.0", 16) ? "DHCP yanıtı alınamamış (APIPA)"
            : In("100.64.0.0", 10) ? "operatör içi (CGNAT)"
            : In("224.0.0.0", 4) ? "çoklu yayın"
            : "genel internet";
    }

    public static string Text(uint ip) => $"{ip >> 24}.{(ip >> 16) & 255}.{(ip >> 8) & 255}.{ip & 255}";

    /// <summary>Dört parçalı yazım zorunludur: IPAddress "10.1"i 10.0.0.1, "010.0.0.1"i sekizlik sayı olarak okur.</summary>
    public static uint? Ip(string text)
    {
        var parts = text.Split('.');
        if (parts.Length != 4) return null;
        uint value = 0;
        foreach (var part in parts)
        {
            if (part.Length is < 1 or > 3 || (part.Length > 1 && part[0] == '0') || !byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var b)) return null;
            value = (value << 8) | b;
        }
        return value;
    }

    public static uint? Ip(IPAddress address) => address.AddressFamily == AddressFamily.InterNetwork ? Ip(address.ToString()) : null;
}
