using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Monitoring;

/// <summary>Kullanıcının yazdığı satırı izleme listesine ekler: "adres" veya "Ad = adres".</summary>
public static class MonitorTargets
{
    internal const int Limit = 30;

    public static bool TryAdd(List<MonitorTarget> list, string? input, out string error)
    {
        var (name, address) = ("", input?.Trim() ?? "");
        // Önce satırın tamamı denenir: adresin kendisinde de '=' olabilir ("https://x.com/?a=b").
        // Aynı nedenle içinde "://" geçen sol taraf ad değildir, bozuk bir adresin başıdır.
        if (!EndpointParser.TryParse(address, out var endpoint) && address.IndexOf('=') is >= 0 and var split
            && !address.AsSpan(0, split).Contains("://", StringComparison.Ordinal))
        {
            (name, address) = (address[..split].Trim(), address[(split + 1)..].Trim());
            if (IsName(name)) EndpointParser.TryParse(address, out endpoint);
        }

        if (endpoint is null)
            error = "Adres anlaşılamadı. Örnek: 192.168.1.1, sunucu:3389, https://site.com";
        else if (EndpointParser.Key(address) is var key && list.Any(t => EndpointParser.Key(t.Address) == key))
            error = "Bu adres zaten izleniyor.";
        else if (list.Count >= Limit)
            error = $"En çok {Limit} adres izlenebilir.";
        else
        {
            error = "";
            if (name.Length == 0) name = endpoint.Kind == ProbeKind.Http ? endpoint.Host : address;
            list.Add(new MonitorTarget { Name = name, Address = address });
        }
        return error.Length == 0;
    }

    /// <summary>
    /// Ad bildirim başlığında görünür: denetim karakteri taşıyamaz. Boşluksuz ve içinde '/' olan sol taraf
    /// ad değil, şeması unutulmuş bir adrestir ("site.com/giris?sonra=ana").
    /// </summary>
    private static bool IsName(string name) =>
        !name.Any(char.IsControl) && (!name.Contains('/') || name.Any(char.IsWhiteSpace));
}
