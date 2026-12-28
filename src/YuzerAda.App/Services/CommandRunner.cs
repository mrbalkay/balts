using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>Hızlı komutları Windows kabuğuyla başlatır.</summary>
internal static class CommandRunner
{
    private const int FileNotFound = 2;
    private const int PathNotFound = 3;
    private const int CancelledByUser = 1223;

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
            Process.Start(new ProcessStartInfo(target)
            {
                UseShellExecute = true,
                Arguments = Environment.ExpandEnvironmentVariables(command.Arguments),
                Verb = command.Admin ? "runas" : "",
                // Bazı programlar dosyalarını kendi klasöründe arar.
                WorkingDirectory = File.Exists(target) ? Path.GetDirectoryName(target) ?? "" : "",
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
