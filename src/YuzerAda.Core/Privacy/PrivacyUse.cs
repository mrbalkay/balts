namespace YuzerAda.Core.Privacy;

/// <summary>Windows'un tuttuğu "bu uygulama mikrofonu/kamerayı en son ne zaman kullandı" kayıtlarını yorumlar.</summary>
public static class PrivacyUse
{
    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ms-teams"] = "Teams", ["MSTeams"] = "Teams", ["msedge"] = "Edge", ["msedgewebview2"] = "Edge", ["olk"] = "Outlook",
        ["WindowsCamera"] = "Kamera", ["WindowsSoundRecorder"] = "Ses Kaydedici", ["obs64"] = "OBS",
    };

    /// <summary>Başlayıp henüz bitmemiş kullanım; bitiş zamanı o süre boyunca sıfırdır.</summary>
    /// <param name="boot">Bilgisayarın açıldığı an; öncesinden açık kalmış kayıt sayılmaz (elektrik kesintisi).</param>
    public static bool IsActive(long start, long stop, long boot) => start != 0 && stop == 0 && start >= boot;

    /// <param name="key">"C:#Program Files#Zoom#Zoom.exe" ya da "Firma.Uygulama_yayıncı".</param>
    public static string Name(string key)
    {
        var name = key;
        if (key.Contains('#'))
        {
            name = key[(key.LastIndexOf('#') + 1)..];
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        }
        else
        {
            if (name.IndexOf('_') is > 0 and var end) name = name[..end];
            name = name[(name.LastIndexOf('.') + 1)..];
        }
        if (name.Length == 0) return "Bir uygulama";
        return Known.TryGetValue(name, out var known) ? known : char.ToUpperInvariant(name[0]) + name[1..];
    }

    public static string Text(IReadOnlyList<string> microphone, IReadOnlyList<string> camera)
    {
        var parts = new List<string>();
        if (microphone.Count > 0) parts.Add("Mikrofon: " + string.Join(", ", microphone));
        if (camera.Count > 0) parts.Add("Kamera: " + string.Join(", ", camera));
        return parts.Count == 0 ? "Şu an mikrofon ve kamera kullanılmıyor" : string.Join(" · ", parts);
    }
}
