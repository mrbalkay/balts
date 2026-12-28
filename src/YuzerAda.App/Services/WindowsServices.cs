using System.ComponentModel;
using System.Runtime.InteropServices;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Windows;

namespace YuzerAda.App.Services;

/// <summary>Bu bilgisayardaki Windows hizmetleri. Okumak yönetici hakkı istemez; başlatmak ister, Windows onay sorar.</summary>
internal static class WindowsServices
{
    private const uint Connect = 0x1, Enumerate = 0x4;
    private const uint Win32 = 0x30, AllStates = 0x3;
    private const int MoreData = 234;

    /// <summary>Kurulu bütün hizmetler.</summary>
    public static List<ServiceReading> All()
    {
        var manager = OpenSCManager(null, null, Connect | Enumerate);
        if (manager == 0) throw new Win32Exception();
        var buffer = nint.Zero;
        try
        {
            List<ServiceReading> all = [];
            uint resume = 0;
            var size = 256 * 1024; // İşlevin kabul ettiği en büyük boyut; sığmayanlar sonraki çağrıda gelir.
            buffer = Marshal.AllocHGlobal(size);
            while (true)
            {
                var done = EnumServicesStatusEx(manager, 0, Win32, AllStates, buffer, (uint)size, out _, out var count, ref resume, null);
                if (!done && Marshal.GetLastPInvokeError() is var error && error != MoreData) throw new Win32Exception(error);
                for (var i = 0; i < count; i++)
                {
                    var s = Marshal.PtrToStructure<ServiceStatus>(buffer + i * Marshal.SizeOf<ServiceStatus>());
                    var name = Marshal.PtrToStringUni(s.Name) ?? "";
                    var title = Marshal.PtrToStringUni(s.Title);
                    all.Add(new ServiceReading(name, string.IsNullOrWhiteSpace(title) ? name : title, s.State switch
                    {
                        4 => ServiceState.Running,
                        1 => ServiceState.Stopped,
                        7 => ServiceState.Paused,
                        _ => ServiceState.Changing,
                    }));
                }
                if (done || count == 0) return all;
            }
        }
        finally
        {
            if (buffer != 0) Marshal.FreeHGlobal(buffer);
            CloseServiceHandle(manager);
        }
    }

    /// <summary>Hizmeti yönetici olarak başlatan komut.</summary>
    public static QuickCommand StartCommand(ServiceEntry service) => new()
    {
        Name = service.Title, Target = "sc.exe", Arguments = $"{(service.State == ServiceState.Paused ? "continue" : "start")} \"{service.Name}\"", Admin = true,
    };

    /// <summary>Hizmeti ve ona bağlı olanları yönetici olarak yeniden başlatan komut.</summary>
    public static QuickCommand RestartCommand(ServiceEntry service) => new()
    {
        Name = service.Title, Target = "powershell.exe",
        Arguments = $"-NoProfile -WindowStyle Hidden -Command \"Restart-Service -Force -Name '{service.Name.Replace("'", "''")}'\"", Admin = true,
    };

    /// <summary>Ad komut satırına yazılacak; tırnak, % ya da denetim karakteri taşıyan ad (olağan değildir) çalıştırılmaz.</summary>
    public static bool CanControl(ServiceEntry service) =>
        service.State != ServiceState.Missing && service.Name.All(c => c is not ('"' or '\\' or '%' or '’' or '‘' or '‚' or '‛') && !char.IsControl(c));

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public nint Name;
        public nint Title;
        public uint Type, State, Accepts, ExitCode, SpecificExitCode, CheckPoint, WaitHint, ProcessId, Flags;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint OpenSCManager(string? machine, string? database, uint access);

    [DllImport("advapi32.dll", EntryPoint = "EnumServicesStatusExW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumServicesStatusEx(nint manager, int level, uint type, uint state, nint buffer, uint size, out uint needed, out uint count, ref uint resume, string? group);

    [DllImport("advapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(nint handle);
}
