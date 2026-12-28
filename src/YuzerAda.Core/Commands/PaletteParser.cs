using System.Text.RegularExpressions;

namespace YuzerAda.Core.Commands;

public enum NetTool { Ping, Dns, Port, Trace }

/// <summary>Palete yazılanın ne anlama geldiği: arama ya da doğrudan yapılacak bir iş.</summary>
public abstract record PaletteInput
{
    private PaletteInput()
    {
    }

    public sealed record Search(string Query) : PaletteInput;

    public sealed record Timer(TimeSpan Duration) : PaletteInput;

    public sealed record Note(string Text) : PaletteInput;

    public sealed record Todo(string Text) : PaletteInput;

    public sealed record Net(NetTool Tool, string Target) : PaletteInput;
}

/// <summary>"10 dk", "not: …", "ping sunucu" gibi yazılanları ayırır; tanımadığı her şey aramadır.</summary>
public static partial class PaletteParser
{
    private const int MaxSeconds = 24 * 60 * 60;

    // Saat, dakika, saniye bu sırayla; her biri isteğe bağlı. Yalnızca ASCII rakam: long.Parse başkasını okumaz.
    // Aradaki boşluk önündeki parçaya bağlıdır: iki ayrı \s* yan yana durursa uzun boşlukta geri izleme karesel büyür.
    [GeneratedRegex(@"^(?:(?<h>[0-9]{1,5})\s*(?:saat|sa)\s*)?(?:(?<m>[0-9]{1,5})\s*(?:dakika|dk)\s*)?(?:(?<s>[0-9]{1,5})\s*(?:saniye|sn))?$")]
    private static partial Regex Duration();

    public static PaletteInput Parse(string? text)
    {
        var trimmed = (text ?? "").Trim();
        // Fold uzunluğu değiştirmez; konumlar özgün yazıyla aynıdır.
        var folded = PaletteSearch.Fold(trimmed);

        if (folded.Length > 0 && Duration().Match(folded) is { Success: true } d)
        {
            var seconds = Number(d, "h") * 3600 + Number(d, "m") * 60 + Number(d, "s");
            if (seconds is >= 1 and <= MaxSeconds) return new PaletteInput.Timer(TimeSpan.FromSeconds(seconds));
        }

        var colon = folded.IndexOf(':');
        if (colon > 0 && trimmed[(colon + 1)..].TrimStart() is { Length: > 0 } rest)
        {
            switch (folded[..colon])
            {
                // "N:\Paylasim" not değil, sürücü yoludur.
                case "n" when trimmed[colon + 1] is '\\' or '/':
                    break;
                case "not" or "n":
                    return new PaletteInput.Note(rest);
                case "yap" or "gorev":
                    return new PaletteInput.Todo(rest);
            }
        }

        const StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
        if (trimmed.Split((char[]?)null, 2, options) is [var word, var target] && Tool(PaletteSearch.Fold(word)) is { } tool)
            return new PaletteInput.Net(tool, target);

        return new PaletteInput.Search(trimmed);
    }

    /// <summary>Yalnızca ön ek yazılmışken ("not:", "ping") ardından ne yazılacağını söyler; yoksa boştur.</summary>
    public static string Hint(string? text) => PaletteSearch.Fold((text ?? "").Trim()) switch
    {
        "not:" or "n:" => "Notu yaz, Enter ile ekle",
        "yap:" or "gorev:" => "Yapılacağı yaz: “yarın 14:30 toplantı”",
        "port" => "Adresi yaz: port sunucu:80,443",
        var word when Tool(word) is not null => $"Adresi yaz: {word} sunucu",
        _ => "",
    };

    /// <summary>Sonuçların üstündeki özel satırın başlığı; arama için boştur.</summary>
    public static string Describe(PaletteInput input) => input switch
    {
        PaletteInput.Timer t => "Geri sayım başlat: " + DurationText(t.Duration),
        PaletteInput.Note n => "Not ekle: " + n.Text,
        PaletteInput.Todo t => "Yapılacak ekle: " + t.Text,
        PaletteInput.Net n => n.Tool switch
        {
            NetTool.Ping => "Ping",
            NetTool.Dns => "DNS sorgusu",
            NetTool.Port => "Port denetimi",
            _ => "Yol izleme",
        } + ": " + n.Target,
        _ => "",
    };

    private static NetTool? Tool(string word) => word switch
    {
        "ping" => NetTool.Ping,
        "dns" or "nslookup" => NetTool.Dns,
        "port" => NetTool.Port,
        "tracert" or "trace" => NetTool.Trace,
        _ => null,
    };

    private static long Number(Match m, string group) => m.Groups[group].Success ? long.Parse(m.Groups[group].Value) : 0;

    /// <summary>"2 sa", "1 sa 30 dk", "10 dk", "1 dk 30 sn": sıfır olan parça yazılmaz.</summary>
    private static string DurationText(TimeSpan duration)
    {
        var (hours, minutes, seconds) = ((int)duration.TotalHours, duration.Minutes, duration.Seconds);
        string?[] parts =
        [
            hours > 0 ? $"{hours} sa" : null,
            minutes > 0 ? $"{minutes} dk" : null,
            seconds > 0 || (hours, minutes) == (0, 0) ? $"{seconds} sn" : null,
        ];
        return string.Join(' ', parts.Where(p => p is not null));
    }
}
