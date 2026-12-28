using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>Hızlı komutları Windows kabuğuyla başlatır.</summary>
internal static class CommandRunner
{
    private const int FileNotFound = 2;
    private const int PathNotFound = 3;
    private const int CancelledByUser = 1223;

    private static IEnumerable<string> SearchFolders()
    {
        var system = Environment.SystemDirectory;
        string[] windows = [system, Environment.GetFolderPath(Environment.SpecialFolder.Windows), Path.Combine(system, @"WindowsPowerShell\v1.0")];
        return windows.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(f => f.Trim('"')).Where(Path.IsPathFullyQualified));
    }

    /// <summary>Komutu çalıştırır; başarılıysa null, değilse gösterilecek kısa iletiyi döndürür.</summary>
    public static string? Run(QuickCommand command) => Run(command, out _);

    /// <summary>
    /// <paramref name="started"/>: kullanıcı yönetici onayını reddettiyse false. Bu bir hata değildir (ileti null döner),
    /// ama "açıldı" demek de yanlış olur.
    /// </summary>
    public static string? Run(QuickCommand command, out bool started)
    {
        started = false;
        try
        {
            // Hedef ve parametreler olduğu gibi kabuğa verilir; cmd.exe /c ile komut satırı kurulmaz.
            var target = Environment.ExpandEnvironmentVariables(command.Target);
            var system = Environment.SystemDirectory;
            var isFile = Path.IsPathFullyQualified(target) && File.Exists(target);
            // Yalnız adı yazılan program geçerli klasörde değil, Windows'ta ve PATH'te aranır (CommandPath).
            if (!isFile) target = CommandPath.Find(target, SearchFolders(), File.Exists) ?? target;
            Process.Start(new ProcessStartInfo(target)
            {
                UseShellExecute = true,
                Arguments = Environment.ExpandEnvironmentVariables(command.Arguments),
                Verb = command.Admin ? "runas" : "",
                // Bazı programlar dosyalarını kendi klasöründe arar.
                WorkingDirectory = isFile ? Path.GetDirectoryName(target) ?? system : system,
            })?.Dispose();
            started = true;
            return null;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == CancelledByUser)
        {
            return null;
        }
        catch (Win32Exception e) when (e.NativeErrorCode is FileNotFound or PathNotFound)
        {
            return $"Bulunamadı: {command.Target}. Bu Windows sürümünde olmayabilir.";
        }
        catch (Exception e)
        {
            Log.Error($"Komut çalıştırılamadı: {command.Target}", e);
            return $"Çalıştırılamadı: {e.Message}";
        }
    }
}
