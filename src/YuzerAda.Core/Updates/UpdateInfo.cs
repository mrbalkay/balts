using System.Text.Json;

namespace YuzerAda.Core.Updates;

public sealed class UpdateSettings
{
    /// <summary>Günde bir kez yeni sürüm var mı diye bakılır.</summary>
    public bool Check { get; set; } = true;

    /// <summary>Haber verilmiş son sürüm; her açılışta yinelenmez.</summary>
    public string? Announced { get; set; }
}

/// <summary>Yayımlanmış sürüm. Sha256 küçük harfli onaltılıktır; indirilen dosya bununla karşılaştırılır.</summary>
public sealed record UpdateInfo(Version Version, Uri Url, long Size, string Sha256, string Notes)
{
    public const string AssetName = "YuzerAda.exe";
    private const int MaxNotes = 600;

    /// <summary>
    /// GitHub'ın "son sürüm" yanıtını okur. Çalışandan yeni değilse, dosyası ya da özeti yoksa veya dosya
    /// beklenen yerde değilse null döner.
    /// </summary>
    /// <param name="source">Dosyanın adresinin başlaması gereken yer.</param>
    public static UpdateInfo? Read(string json, Version current, string source)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Flag(root, "draft") || Flag(root, "prerelease")) return null;
            if (!Version.TryParse(Text(root, "tag_name")?.TrimStart('v', 'V'), out var version) || Three(version) <= Three(current)) return null;
            if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
            foreach (var asset in assets.EnumerateArray().Where(a => a.ValueKind == JsonValueKind.Object && Text(a, "name") == AssetName))
            {
                var digest = Text(asset, "digest") ?? "";
                var hash = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..].ToLowerInvariant() : "";
                if (hash.Length != 64 || !hash.All(char.IsAsciiHexDigit)) return null;
                if (Text(asset, "browser_download_url") is not { } url || !url.StartsWith(source, StringComparison.Ordinal) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
                // "…/download/../../baska/depo" gibi yazılmış adres çözülünce başka yere düşerdi.
                if (!uri.AbsoluteUri.StartsWith(source, StringComparison.Ordinal)) return null;
                var size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var bytes) ? bytes : 0;
                if (size <= 0) return null;
                var notes = (Text(root, "body") ?? "").Trim();
                return new UpdateInfo(Three(version), uri, size, hash, notes.Length > MaxNotes ? notes[..MaxNotes] + "…" : notes);
            }
        }
        catch (JsonException)
        {
            // GitHub yerine bir oturum sayfası yanıt vermiş olabilir.
        }
        return null;
    }

    /// <summary>"0.12" ile "0.12.0.0" aynı sürümdür.</summary>
    public static Version Three(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static bool Flag(JsonElement e, string name) => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;
}
