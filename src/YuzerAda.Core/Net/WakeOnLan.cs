namespace YuzerAda.Core.Net;

/// <summary>Ağdan uyandırılacak cihaz.</summary>
public sealed class WakeDevice
{
    public string Name { get; set; } = "";

    /// <summary>"AA:BB:CC:DD:EE:FF"</summary>
    public string Mac { get; set; } = "";
}

/// <summary>Kapalı bilgisayarı açan "sihirli paket" ve cihaz listesi.</summary>
public static class WakeOnLan
{
    public const int Limit = 30;

    /// <summary>"AA:BB:CC:DD:EE:FF", "aa-bb-…", "aabb.ccdd.eeff" ya da bitişik 12 hane; değilse null.</summary>
    public static string? Mac(string? text)
    {
        text = (text ?? "").Trim();
        var digits = string.Concat(text.Where(c => c is not (':' or '-' or '.' or ' ')));
        if (digits.Length != 12 || !digits.All(char.IsAsciiHexDigit)) return null;
        if (text.Length is not (12 or 14 or 17)) return null;
        // Hepsi sıfır, hepsi F ve çoklu yayın adresleri bir ağ kartına ait olamaz.
        var bytes = Convert.FromHexString(digits);
        return (bytes[0] & 1) == 1 || bytes.All(b => b == 0) ? null : string.Join(':', bytes.Select(b => b.ToString("X2")));
    }

    public static byte[] Packet(string mac)
    {
        var address = Convert.FromHexString(mac.Replace(":", ""));
        byte[] packet = [.. Enumerable.Repeat((byte)0xFF, 6), .. Enumerable.Repeat(address, 16).SelectMany(a => a)];
        return packet;
    }

    /// <summary>"Ad = MAC", "Ad = IP" ya da yalnızca MAC/IP. IP yazıldıysa Mac boştur; açık cihazın kartı ağdan öğrenilir.</summary>
    public static (string Name, string? Mac, string? Ip)? Read(string? input)
    {
        var text = (input ?? "").Trim();
        var split = text.LastIndexOf('=');
        var name = split < 0 ? "" : text[..split].Trim();
        var target = text[(split + 1)..].Trim();
        if (name.Any(char.IsControl)) return null;
        if (Mac(target) is { } mac) return (name.Length > 0 ? name : mac, mac, null);
        return Subnet.Ip(target) is not null ? (name.Length > 0 ? name : target, null, target) : null;
    }

    public static bool TryAdd(List<WakeDevice> list, string name, string mac, out string error)
    {
        error = list.Any(d => d.Mac == mac) ? "Bu cihaz zaten listede."
            : list.Count >= Limit ? $"En çok {Limit} cihaz eklenebilir."
            : "";
        if (error.Length > 0) return false;
        list.Add(new WakeDevice { Name = name, Mac = mac });
        return true;
    }

    internal static List<WakeDevice> Clean(List<WakeDevice>? list) =>
        [.. (list ?? []).Where(d => d is not null && Mac(d.Mac) is not null)
            .Select(d => new WakeDevice { Name = string.IsNullOrWhiteSpace(d.Name) ? Mac(d.Mac)! : d.Name.Trim(), Mac = Mac(d.Mac)! }).DistinctBy(d => d.Mac).Take(Limit)];
}
