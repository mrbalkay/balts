using System.Security;
using Microsoft.Win32;

namespace YuzerAda.App.Services;

/// <summary>Kullanıcının oturum açılışında başlatma; yönetici izni gerektirmez.</summary>
public sealed class StartupService
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "YuzerAda";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>Uygulama taşındıysa eski yol geçersizdir ve kapalı sayılır.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedPath);
            // Görev Yöneticisi'nden kapatılınca ilk baytın son biti 1 olur.
            var disabled = approved?.GetValue(ValueName) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
            return !disabled && key?.GetValue(ValueName) as string == Command;
        }
        set
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedPath, writable: true);
                approved?.DeleteValue(ValueName, throwOnMissingValue: false);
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
