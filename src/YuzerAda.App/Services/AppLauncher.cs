using System.Diagnostics;

namespace YuzerAda.App.Services;

internal static class AppLauncher
{
    /// <summary>Bildirimi gönderen uygulamayı Başlat menüsündeki kaydıyla açar.</summary>
    public static void OpenApp(string? appId)
    {
        if (string.IsNullOrEmpty(appId)) return;
        var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        start.ArgumentList.Add($@"shell:AppsFolder\{appId}");
        Run(start);
    }

    /// <summary>Dosya, klasör veya ms-settings adresi açar.</summary>
    public static void Open(string target) => Run(new ProcessStartInfo(target) { UseShellExecute = true });

    private static void Run(ProcessStartInfo start)
    {
        try { Process.Start(start)?.Dispose(); }
        catch (Exception e) { Log.Error("Açılamadı", e); }
    }
}
