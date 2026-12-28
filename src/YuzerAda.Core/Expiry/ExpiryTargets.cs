using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Expiry;

/// <param name="IsAdded">Kullanıcı bu listeye kendisi ekledi. Sunucular listesinden gelen site yalnızca sertifika için sorulur.</param>
public sealed record ExpiryTarget(string Host, int Port, bool IsAdded)
{
    public string Name => Port == 443 ? Host : $"{Host}:{Port}";

    /// <summary>
    /// Bitişi sorulacak alan adı. Soru kayıt kuruluşuna gider; bu yüzden yalnızca kullanıcının buraya eklediği adreste sorulur.
    /// </summary>
    public string? Domain => IsAdded ? Domains.Registrable(Host) : null;
}

/// <summary>Sertifikası ve alan adı izlenen adresler.</summary>
public static class ExpiryTargets
{
    internal const int Limit = 50;

    public static bool TryAdd(List<string> list, string? input, out string error)
    {
        var text = input?.Trim() ?? "";
        if (!EndpointParser.TryParse(text, out var endpoint)) error = "Adres anlaşılamadı. Örnek: site.com, posta.site.com:993";
        else if (endpoint.Url is { Scheme: "http" }) error = "Sertifika https adreslerinde olur; başında https:// ile ya da yalnızca adıyla yazın.";
        else if (Parse(text, true) is var target && list.Any(t => Parse(t, true) == target)) error = "Bu adres zaten izleniyor.";
        else if (list.Count >= Limit) error = $"En çok {Limit} adres izlenebilir.";
        else
        {
            error = "";
            list.Add(target!.Name);
        }
        return error.Length == 0;
    }

    /// <summary>Kullanıcının ekledikleri, ardından Sunucular listesindeki https siteleri.</summary>
    public static IReadOnlyList<ExpiryTarget> Build(ToolSettings settings) =>
        [.. settings.Expiries.Select(t => Parse(t, true))
            .Concat(settings.Monitors.Where(m => m.Address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)).Select(m => Parse(m.Address, false)))
            .OfType<ExpiryTarget>().DistinctBy(t => t.Name)];

    /// <summary>Ayarlardaki kaydı çözer; anlaşılmayan null.</summary>
    internal static ExpiryTarget? Parse(string? text, bool isAdded)
    {
        if (!EndpointParser.TryParse(text, out var endpoint) || endpoint.Url is { Scheme: "http" }) return null;
        var host = endpoint.Host.ToLowerInvariant();
        return new ExpiryTarget(host.Contains(':') ? $"[{host}]" : host, endpoint.Port == 0 ? 443 : endpoint.Port, isAdded);
    }
}
