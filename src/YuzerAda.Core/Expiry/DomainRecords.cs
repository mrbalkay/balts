using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using YuzerAda.Core.Net;

namespace YuzerAda.Core.Expiry;

/// <summary>Kayıt kuruluşlarının RDAP ve WHOIS yanıtlarını okur. Yanıtlar dışarıdan gelir; bozuk olan null verir.</summary>
public static partial class DomainRecords
{
    private static readonly string[] Formats = ["yyyy-MM-dd", "yyyy/MM/dd", "yyyy.MM.dd", "yyyyMMdd", "yyyy-MMM-dd", "dd-MMM-yyyy", "d.M.yyyy", "dd/MM/yyyy"];

    /// <summary>IANA'nın RDAP listesinden bu alan adının sorulacağı adres; uzantı listede yoksa null.</summary>
    public static Uri? RdapUrl(string bootstrapJson, string domain)
    {
        var tld = domain[(domain.LastIndexOf('.') + 1)..];
        return Read(bootstrapJson, root =>
        {
            foreach (var service in root.GetProperty("services").EnumerateArray())
            {
                if (!service[0].EnumerateArray().Any(t => string.Equals(t.GetString(), tld, StringComparison.OrdinalIgnoreCase))) continue;
                var server = service[1].EnumerateArray().Select(u => u.GetString()).FirstOrDefault(u => u?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true);
                return server is not null && Uri.TryCreate($"{server.TrimEnd('/')}/domain/{domain}", UriKind.Absolute, out var url) ? url : null;
            }
            return null;
        });
    }

    public static DateTimeOffset? RdapExpiry(string json)
    {
        var text = Read(json, root => root.GetProperty("events").EnumerateArray()
            .Where(e => e.GetProperty("eventAction").GetString() == "expiration").Select(e => e.GetProperty("eventDate").GetString()).FirstOrDefault());
        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
    }

    /// <summary>IANA'nın WHOIS yanıtındaki yetkili sunucu.</summary>
    public static string? WhoisServer(string text) =>
        ServerLine().Match(text) is { Success: true } m && HostSyntax.IsHostName(m.Groups[1].Value) ? m.Groups[1].Value : null;

    public static DateTimeOffset? WhoisExpiry(string text)
    {
        foreach (Match m in ExpiryLine().Matches(text))
        {
            if (DateTime.TryParseExact(m.Groups[1].Value.TrimEnd('.'), Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
                return new DateTimeOffset(at, TimeSpan.Zero);
        }
        return null;
    }

    private static T? Read<T>(string json, Func<JsonElement, T?> read) where T : class
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return read(document.RootElement);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null; // Beklenen biçimde değil.
        }
    }

    [GeneratedRegex(@"^[ \t]*whois:[ \t]*(\S+)[ \t]*\r?$", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ServerLine();

    // Saat kısmı alınmaz; gün yeter.
    [GeneratedRegex(@"^[ \t]*(?:registry expiry date|registrar registration expiration date|expir(?:es|es on|es at|y|y date|e date|ation|ation date|ation time)|paid-till|renewal date|validity)[ \t.]*:[ \t]*([0-9A-Za-z./-]+?)(?:T[0-9:.]+\S*)?(?:[ \t].*)?\r?$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ExpiryLine();
}
