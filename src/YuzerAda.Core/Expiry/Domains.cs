using System.Globalization;
using System.Net;
using YuzerAda.Core.Net;

namespace YuzerAda.Core.Expiry;

/// <summary>Sunucu adından, kayıt kuruluşunda kayıtlı alan adını bulur.</summary>
public static class Domains
{
    // Yalnızca iç ağda geçerli uzantılar; bunların kaydı yoktur, dışarıya da sorulmamalıdır.
    private static readonly HashSet<string> Private =
        ["local", "lan", "internal", "intranet", "private", "corp", "home", "localdomain", "localhost", "arpa", "test", "example", "invalid", "onion"];

    // Altında kayıt yapılan ikinci düzey uzantılar ("com.tr"). Tam listesi binlerce satırdır; yaygın olanlar yeter,
    // listede olmayan bir uzantıda sorgu yalnızca sonuçsuz kalır.
    private static readonly HashSet<string> SecondLevel = ["com", "net", "org", "co", "gov", "edu", "ac", "or", "ne", "go", "gob", "ltd", "plc", "sch", "gen"];
    private static readonly HashSet<string> TurkishSecondLevel =
        ["com", "net", "org", "gov", "edu", "bel", "k12", "av", "dr", "web", "gen", "name", "tel", "info", "biz", "tv", "pol", "mil", "tsk", "kep", "bbs"];

    /// <summary>"www.site.com.tr" → "site.com.tr". IP adresi, tek sözcüklük ad ve iç ağ adlarında null.</summary>
    public static string? Registrable(string host)
    {
        if (host.Contains(':') || !HostSyntax.IsHostName(host) || IPAddress.TryParse(host, out _)) return null;
        string ascii;
        try { ascii = new IdnMapping().GetAscii(host.TrimEnd('.')).ToLowerInvariant(); }
        catch (ArgumentException) { return null; }
        var labels = ascii.Split('.');
        if (labels.Length < 2 || Private.Contains(labels[^1])) return null;
        var known = labels[^1] == "tr" ? TurkishSecondLevel : SecondLevel;
        var take = labels[^1].Length == 2 && known.Contains(labels[^2]) ? 3 : 2;
        return labels.Length < take ? null : string.Join('.', labels[^take..]);
    }
}
