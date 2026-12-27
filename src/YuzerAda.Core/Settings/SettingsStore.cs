using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace YuzerAda.Core.Settings;

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public AppSettings Load()
    {
        if (!File.Exists(path)) return new AppSettings().Normalize();
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options)
                ?? throw new JsonException("Ayar dosyası boş.");
            return settings.Normalize();
        }
        catch (JsonException)
        {
            // İlk yedek, notların tek sağlam kopyası olabilir; üzerine yazılmaz.
            var backup = path + ".bak";
            if (File.Exists(backup)) backup = $"{path}.{Guid.NewGuid():N}.bak";
            File.Copy(path, backup);
            return new AppSettings().Normalize();
        }
    }

    /// <summary>Yarım dosya kalmasın diye önce geçici dosyaya yazar.</summary>
    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, settings, Options);
            stream.Flush(flushToDisk: true); // Elektrik kesilirse boş dosya kalmasın.
        }
        File.Move(temp, path, overwrite: true);
    }
}
