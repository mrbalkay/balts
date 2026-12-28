namespace YuzerAda.Core.Net;

/// <summary>Bir ağ bağdaştırıcısının özeti; değerleri uygulama katmanı doldurur.</summary>
public sealed record AdapterInfo(string Name, string Address, int PrefixLength, string? Gateway, IReadOnlyList<string> Dns, string? Mac);

/// <summary>Ağ araçlarının sonuç kutusunda gösterilen ve panoya kopyalanan düz metinler.</summary>
public static class NetReport
{
    /// <summary>Yankıların özeti. Her yankı için bir kayıt: yanıt gelmediyse null, geldiyse gidiş dönüş süresi (ms).</summary>
    public static string Ping(string host, string? address, IReadOnlyList<long?> replies)
    {
        List<string> lines = [address is null || address.Equals(host, StringComparison.OrdinalIgnoreCase) ? host : $"{host} [{address}]"];
        if (replies.Count == 0) return lines[0];

        var times = replies.OfType<long>().ToList();
        var loss = Math.Round((replies.Count - times.Count) * 100.0 / replies.Count, MidpointRounding.AwayFromZero);
        lines.Add($"{replies.Count} gönderildi, {times.Count} alındı, %{loss:0} kayıp");
        lines.Add(times.Count == 0
            ? "Yanıt yok"
            : $"en az {Ms(times.Min())} · ortalama {Ms((long)Math.Round(times.Average(t => (double)t), MidpointRounding.AwayFromZero))} · en çok {Ms(times.Max())}");
        return string.Join('\n', lines);
    }

    public static string Port(int port, bool open, long ms)
    {
        var name = NetQuery.PortName(port);
        var label = name.Length == 0 ? $"{port}" : $"{port} {name}";
        return open ? $"{label}: açık · {Ms(ms)}" : $"{label}: kapalı";
    }

    /// <summary>İz sürmenin bir satırı; adres yoksa atlama yanıt vermemiştir.</summary>
    public static string Hop(int ttl, string? address, long? ms) =>
        address is null ? $"{ttl,2}  *  zaman aşımı"
        : ms is { } time ? $"{ttl,2}  {address}  {Ms(time)}"
        : $"{ttl,2}  {address}";

    /// <summary>Çözümleme sonucu: önce adresler, sonra varsa adlar.</summary>
    public static string Dns(string host, IReadOnlyList<string> addresses, IReadOnlyList<string> names)
    {
        List<string> lines = [host, .. addresses.Select(a => "  " + a)];
        if (names.Count > 0) lines.AddRange(["Adlar:", .. names.Select(n => "  " + n)]);
        if (lines.Count == 1) lines.Add("Kayıt bulunamadı");
        return string.Join('\n', lines);
    }

    /// <summary>Bağdaştırıcı özeti; boş alanların satırı yazılmaz, maske yalnızca IPv4 adresinde gösterilir.</summary>
    public static string Adapter(AdapterInfo adapter)
    {
        List<string> lines = [adapter.Name];
        if (!string.IsNullOrWhiteSpace(adapter.Address))
        {
            var mask = adapter.Address.Contains(':') ? "" : Mask(adapter.PrefixLength);
            lines.Add($"  IP: {adapter.Address}/{adapter.PrefixLength}" + (mask.Length == 0 ? "" : $" ({mask})"));
        }
        if (!string.IsNullOrWhiteSpace(adapter.Gateway)) lines.Add($"  Ağ geçidi: {adapter.Gateway}");
        if (adapter.Dns.Count > 0) lines.Add($"  DNS: {string.Join(", ", adapter.Dns)}");
        if (!string.IsNullOrWhiteSpace(adapter.Mac)) lines.Add($"  MAC: {adapter.Mac}");
        return string.Join('\n', lines);
    }

    /// <summary>IPv4 alt ağ maskesi; 0..32 dışındaki önek için boş metin.</summary>
    public static string Mask(int prefixLength)
    {
        if (prefixLength is < 0 or > 32) return "";
        var mask = prefixLength == 0 ? 0 : uint.MaxValue << (32 - prefixLength);
        return $"{mask >> 24}.{(mask >> 16) & 255}.{(mask >> 8) & 255}.{mask & 255}";
    }

    /// <summary>Windows araçları gibi: 1 ms'nin altı "&lt;1 ms" yazılır.</summary>
    private static string Ms(long ms) => ms <= 0 ? "<1 ms" : $"{ms} ms";
}
