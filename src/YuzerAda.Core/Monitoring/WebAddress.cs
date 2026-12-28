namespace YuzerAda.Core.Monitoring;

/// <summary>İzlenen bir adresin yönetim sayfası nerede olabilir?</summary>
public static class WebAddress
{
    // Cihaz ve yönetim yazılımlarının sık kullandıkları: Proxmox 8006, Cockpit 9090, Webmin 10000.
    private static readonly (string Scheme, int Port)[] Common =
        [("https", 443), ("http", 80), ("https", 8443), ("http", 8080), ("https", 8006), ("https", 9090), ("https", 10000)];

    // Bu kapılarda başka hizmetler vardır; web isteği yollamak yalnızca onların günlüğünü kirletir.
    private static readonly HashSet<int> OtherServices =
        [21, 22, 23, 25, 53, 88, 110, 111, 135, 139, 143, 389, 445, 465, 515, 587, 636, 993, 995, 1433, 1521, 3268, 3269, 3306, 3389, 5432, 6379, 9100];

    /// <summary>
    /// Denenecek sayfalar, en olasısı başta. Site olarak yazılmış adres tektir ve sorulmadan açılabilir.
    /// Bölge kimlikli IPv6 adresini tarayıcılar açmaz; onda liste boştur.
    /// </summary>
    public static IReadOnlyList<Uri> Candidates(string? address)
    {
        if (!EndpointParser.TryParse(address, out var endpoint) || endpoint.Host.Contains('%')) return [];
        if (endpoint.Url is { } url) return [url];

        IEnumerable<(string Scheme, int Port)> own = endpoint.Port switch
        {
            0 => [],
            80 => [("http", 80)],
            443 => [("https", 443)],
            var port when OtherServices.Contains(port) => [],
            var port => [("https", port), ("http", port)],
        };
        var host = endpoint.Host.Contains(':') ? $"[{endpoint.Host}]" : endpoint.Host;
        return [.. own.Concat(Common).Distinct()
            .Select(c => Uri.TryCreate($"{c.Scheme}://{host}:{c.Port}/", UriKind.Absolute, out var page) ? page : null).OfType<Uri>()];
    }
}
