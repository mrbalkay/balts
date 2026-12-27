using System.Security;
using Microsoft.Win32;

namespace YuzerAda.App.Services;

/// <summary>Kullanıcının oturum açılışında başlatma; yönetici izni gerektirmez.</summary>
public sealed class StartupService
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "YuzerAda";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>Uygulama taşındıysa eski yol geçersizdir ve kapalı sayılır.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
            return key?.GetValue(ValueName) as string == Command;
        }
        set
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
                if (value) key.SetValue(ValueName, Command);
                else key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or SecurityException)
            {
                Log.Error("Başlangıç ayarı değiştirilemedi", e);
            }
        }
    }
}
