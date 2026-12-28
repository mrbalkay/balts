using System.Globalization;
using System.Text.Json;
using YuzerAda.Core.Display;
using YuzerAda.Core.Net;

namespace YuzerAda.Core.Health;

public sealed record HealthDisk(string Name, long Size, long Free)
{
    public double Used => Size <= 0 ? 0 : Math.Clamp(1 - (double)Free / Size, 0, 1);
}

public sealed record StoppedService(string Name, string Title);

/// <summary>Bir sunucunun son okunuşu. Error doluysa okunamamıştır, diğer alanlar boştur.</summary>
public sealed record HealthReading(string Server, string? Error, IReadOnlyList<HealthDisk> Disks, double Memory, DateTimeOffset? Started, IReadOnlyList<StoppedService> Services)
{
    public static HealthReading Failed(string server, string error) => new(server, error, [], 0, null, []);
}

public static class HealthServers
{
    public const int Limit = 20;
    public static readonly int[] Levels = [80, 85, 90, 95];

    /// <summary>Yalnızca bilgisayar adı ya da IP; "localhost" bu bilgisayardır.</summary>
    public static string? Parse(string? text)
    {
        text = text?.Trim() ?? "";
        return text.Length > 0 && !text.Contains(':') && HostSyntax.IsHostName(text) ? text : null;
    }

    public static bool TryAdd(List<string> list, string? input, out string error)
    {
        var name = Parse(input);
        error = name is null ? "Yalnızca bilgisayar adını yaz. Örnek: SRV-DOSYA"
            : list.Contains(name, StringComparer.OrdinalIgnoreCase) ? "Bu sunucu zaten listede."
            : list.Count >= Limit ? $"En çok {Limit} sunucu eklenebilir."
            : "";
        if (error.Length > 0) return false;
        list.Add(name!);
        return true;
    }

    internal static List<string> Clean(List<string>? list) =>
        [.. (list ?? []).Select(Parse).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(Limit)];
}

/// <summary>PowerShell'in yazdığı JSON'u okur.</summary>
public static class HealthParser
{
    /// <summary>İstenen her sunucu için bir sonuç; çıktıda bulunmayan sunucu "yanıt vermedi" sayılır.</summary>
    public static IReadOnlyList<HealthReading> Parse(string? json, IReadOnlyList<string> servers)
    {
        Dictionary<string, HealthReading> read = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var document = JsonDocument.Parse((json ?? "").Trim().TrimStart('\uFEFF'));
            foreach (var e in Items(document.RootElement, "servers"))
                if (Text(e, "name") is { Length: > 0 } name) read[name] = Server(name, e);
        }
        catch (JsonException)
        {
            // Çıktı yarım kaldı ya da hiç gelmedi.
        }
        return [.. servers.Select(s => read.TryGetValue(s, out var r) ? r with { Server = s } : HealthReading.Failed(s, "Yanıt vermedi"))];
    }

    private static HealthReading Server(string name, JsonElement e)
    {
        if (Text(e, "error") is { Length: > 0 } error) return HealthReading.Failed(name, Reason(error));
        long total = Number(e, "memTotal"), free = Number(e, "memFree");
        return new HealthReading(name, null,
            [.. Items(e, "disks").Select(d => new HealthDisk(Text(d, "name") ?? "?", Number(d, "size"), Number(d, "free"))).Where(d => d.Size > 0)],
            total <= 0 ? 0 : Math.Clamp(1 - (double)free / total, 0, 1),
            DateTimeOffset.TryParse(Text(e, "started"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var started) ? started : null,
            [.. Items(e, "services").Select(s => new StoppedService(Text(s, "name") ?? "", Text(s, "title") ?? Text(s, "name") ?? "")).Where(s => s.Name.Length > 0)]);
    }

    /// <summary>Windows'un hata kodunun kısa Türkçesi. Kodlar sözcüklerden önce gelir: iletiler Windows'un dilindedir.</summary>
    internal static string Reason(string error)
    {
        bool Has(string part) => error.Contains(part, StringComparison.OrdinalIgnoreCase);
        return Has("80070005") || Has("AccessDenied") || Has("PermissionDenied") ? "Yetki yok: bu sunucuda yönetici olmalısın"
            : Has("803380e4") || Has("8033809d") || Has("8009030e") || Has("80090311") ? "Ad bulunamadı ya da etki alanında değil; IP yerine adını yaz"
            : Has("80338126") || Has("80338012") || Has("803380e5") ? "WinRM yanıt vermedi: sunucuda uzaktan yönetim kapalı olabilir"
            : "Okunamadı";
    }

    private static IEnumerable<JsonElement> Items(JsonElement e, string name) =>
        e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var p) ? []
            : p.ValueKind == JsonValueKind.Array ? p.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.Object)
            : p.ValueKind == JsonValueKind.Object ? [p] : []; // PowerShell tek öğeli diziyi bazen öğenin kendisi olarak yazar.

    private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static long Number(JsonElement e, string name) => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetDouble(out var v) ? (long)v : 0;
}

/// <summary>Son okunuşlar ve haber verilecek değişimler.</summary>
public sealed class HealthBoard
{
    /// <summary>Eşiğin çevresinde gidip gelen disk her seferinde haber vermesin.</summary>
    private const double Slack = 0.02;

    private readonly Dictionary<string, HealthReading> _last = new(StringComparer.OrdinalIgnoreCase);

    public HealthReading? Find(string server) => _last.GetValueOrDefault(server);

    /// <param name="alerted">Dolduğu haber verilmiş diskler ("sunucu|C:"); yerinde değiştirilir ve ayarlarda saklanır, açılışta yinelenmez.</param>
    public IReadOnlyList<(string Title, string Detail)> Update(IReadOnlyList<HealthReading> readings, int diskPercent, List<string> alerted)
    {
        List<(string, string)> news = [];
        foreach (var reading in readings)
        {
            var before = Find(reading.Server);
            if (reading.Error is not null)
            {
                _last[reading.Server] = reading;
                continue;
            }
            foreach (var disk in reading.Disks)
            {
                var key = $"{reading.Server}|{disk.Name}".ToUpperInvariant();
                if (disk.Used * 100 >= diskPercent)
                {
                    if (alerted.Contains(key)) continue;
                    alerted.Add(key);
                    news.Add(($"{reading.Server} {disk.Name} dolmak üzere", $"{HealthText.Percent(disk.Used)} dolu · {HealthText.Size(disk.Free)} boş"));
                }
                else if (disk.Used < diskPercent / 100.0 - Slack) alerted.Remove(key);
            }
            // İlk okuyuşta zaten duran hizmet yeni bir olay değildir; listede görünür.
            if (_healthy.TryGetValue(reading.Server, out var known))
            {
                var stopped = reading.Services.Where(s => !known.Contains(s.Name)).Select(s => s.Title).ToList();
                if (stopped.Count > 0) news.Add(($"{reading.Server}: {(stopped.Count == 1 ? stopped[0] + " durdu" : $"{stopped.Count} hizmet durdu")}", stopped.Count == 1 ? "Kendiliğinden başlaması gereken hizmet" : string.Join(", ", stopped)));
            }
            _healthy[reading.Server] = reading.Services.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _last[reading.Server] = reading;
        }
        return news;
    }

    // Arada okunamayan sunucu dönünce eski duran hizmetler yeni sanılmasın diye ayrı tutulur.
    private readonly Dictionary<string, HashSet<string>> _healthy = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Listeden çıkarılan sunucuları unutur.</summary>
    public void Keep(IReadOnlyCollection<string> servers, List<string> alerted)
    {
        foreach (var name in _last.Keys.Where(n => !servers.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList())
        {
            _last.Remove(name);
            _healthy.Remove(name);
        }
        alerted.RemoveAll(a => !servers.Any(s => a.StartsWith(s.ToUpperInvariant() + "|", StringComparison.Ordinal)));
    }
}

public static class HealthText
{
    public static string Percent(double value) => $"%{Math.Floor(value * 100):0}";

    /// <summary>"1,4 TB", "82 GB", "640 MB"</summary>
    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 40 => string.Create(Format.Turkish, $"{bytes / (double)(1L << 40):0.#} TB"),
        >= 1L << 30 => string.Create(Format.Turkish, $"{bytes / (double)(1L << 30):0} GB"),
        _ => string.Create(Format.Turkish, $"{bytes / (double)(1L << 20):0} MB"),
    };

    /// <summary>Kapalı satırın yazısı: en dolu disk, bellek, varsa duran hizmet sayısı.</summary>
    public static string Status(HealthReading? r)
    {
        if (r is null) return "Okunuyor…";
        if (r.Error is not null) return r.Error;
        List<string> parts = [];
        if (r.Disks.MaxBy(d => d.Used) is { } disk) parts.Add($"{disk.Name} {Percent(disk.Used)}");
        parts.Add($"Bellek {Percent(r.Memory)}");
        if (r.Services.Count > 0) parts.Add($"{r.Services.Count} duran");
        return string.Join(" · ", parts);
    }

    public static string Uptime(DateTimeOffset started, DateTimeOffset now) => (now - started) switch
    {
        { TotalDays: >= 1 } t => $"{(int)t.TotalDays} gündür açık",
        { TotalHours: >= 1 } t => $"{(int)t.TotalHours} saattir açık",
        _ => "Az önce açıldı",
    };
}
