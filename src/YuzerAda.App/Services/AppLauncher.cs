using System.Diagnostics;
using System.IO;

namespace YuzerAda.App.Services;

internal static class AppLauncher
{
    /// <summary>Bildirimi gönderen uygulamayı açar. Başlat menüsünde kaydı yoksa açamaz ve false döner.</summary>
    public static bool OpenApp(string? appId)
    {
        if (string.IsNullOrEmpty(appId)) return false;
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
            var app = shell.NameSpace("shell:AppsFolder")?.ParseName(appId);
            if (app is null) return false;
            app.InvokeVerb();
            return true;
        }
        catch (Exception e)
        {
            Log.Error("Uygulama açılamadı", e);
            return false;
        }
    }

    /// <summary>Dosya, klasör veya ms-settings adresi açar.</summary>
    public static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target)
        {
            UseShellExecute = true,
            // Bazı programlar dosyalarını kendi klasöründe arar.
            WorkingDirectory = File.Exists(target) ? Path.GetDirectoryName(target) : "",
        })?.Dispose(); }
        catch (Exception e) { Log.Error("Açılamadı", e); }
    }
}
