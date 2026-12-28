using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using YuzerAda.Core.Processes;

namespace YuzerAda.App.Services;

/// <summary>Çalışan programları okur ve sonlandırır.</summary>
internal static class ProcessService
{
    private const int SystemProcessInformation = 5;
    private const int LengthMismatch = unchecked((int)0xC0000004);

    /// <summary>
    /// Bütün süreçler tek çağrıda okunur: Process sınıfı her sürece ayrı ayrı erişir, yönetici olmayana korunan
    /// süreçlerin işlemci süresini vermez.
    /// </summary>
    public static IReadOnlyList<ProcessSample> Read()
    {
        var size = 1 << 20;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQuerySystemInformation(SystemProcessInformation, buffer, size, out var needed);
                if (status == LengthMismatch)
                {
                    size = Math.Max(needed, size) + (1 << 16); // Bu arada yeni süreç başlayabilir.
                    continue;
                }
                if (status < 0) throw new Win32Exception($"Süreçler okunamadı (0x{status:X8})");
                unsafe
                {
                    return ProcessTable.Parse(new ReadOnlySpan<byte>((void*)buffer, Math.Min(needed, size)), buffer);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        throw new Win32Exception("Süreçler okunamadı");
    }

    /// <summary>Programın bütün süreçlerini sonlandırır. Hata yoksa null.</summary>
    public static string? End(ProcessGroup group)
    {
        var (ended, denied) = (0, 0);
        foreach (var member in group.Members)
        {
            try
            {
                using var process = Process.GetProcessById(member.Id);
                // Liste okunduktan sonra kapanan sürecin numarasını başka bir program almış olabilir.
                if (process.StartTime.ToFileTimeUtc() != member.Started) continue;
                process.Kill();
                ended++;
            }
            catch (Win32Exception)
            {
                denied++;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                // Zaten kapanmış.
            }
        }
        return denied == 0 ? null
            : ended == 0 ? $"{group.Name} sonlandırılamadı: yönetici yetkisi gerekiyor."
            : $"{group.Name}: {ended} süreç sonlandırıldı, {denied} süreç yönetici yetkisi istiyor.";
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int kind, nint buffer, int length, out int needed);
}
