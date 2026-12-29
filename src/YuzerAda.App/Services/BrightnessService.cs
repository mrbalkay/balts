using System.Management;
using System.Windows.Threading;
using YuzerAda.App.Interop;

namespace YuzerAda.App.Services;

/// <param name="Id">Dizüstünün kendi ekranı için WMI adı, dış ekran için "ekran sırası:aygıt sırası".</param>
/// <param name="Level">0..1</param>
public sealed record BrightDisplay(string Id, string Name, bool IsBuiltIn, double Level);

/// <summary>
/// Dizüstü ekranının parlaklığını Windows'tan (WMI), dış ekranlarınkini ekranın kendisinden (DDC/CI) okur ve değiştirir.
/// Ekranlar yavaş yanıt verdiği için bütün iş arka planda ve sırayla yapılır.
/// </summary>
public sealed class BrightnessService
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly Dictionary<string, double> _wanted = [];

    public IReadOnlyList<BrightDisplay> Displays { get; private set; } = [];

    /// <summary>UI iş parçacığında çalışır.</summary>
    public event Action? Changed;

    public async void Read()
    {
        try
        {
            await _turn.WaitAsync();
            try
            {
                var found = await Task.Run(() => (List<BrightDisplay>)[.. BuiltIn(), .. External()]);
                // Okuma sürerken seçilen düzey ekrana birazdan gider; eskisi görünmesin.
                Displays = [.. found.Select(d => _wanted.TryGetValue(d.Id, out var level) ? d with { Level = level } : d)];
            }
            finally { _turn.Release(); }
            Changed?.Invoke();
        }
        catch (Exception e)
        {
            Log.Error("Parlaklık okunamadı", e);
        }
    }

    /// <summary>Art arda gelen isteklerden yalnızca sonuncusu ekrana gider.</summary>
    public async void Set(BrightDisplay display, double level)
    {
        _dispatcher.VerifyAccess();
        level = Math.Clamp(level, 0, 1);
        Displays = [.. Displays.Select(d => d.Id == display.Id ? d with { Level = level } : d)];
        _wanted[display.Id] = level;
        try
        {
            await _turn.WaitAsync();
            try
            {
                if (!_wanted.Remove(display.Id, out var last)) return;
                await Task.Run(() => Apply(display, last));
            }
            finally { _turn.Release(); }
        }
        catch (Exception e)
        {
            Log.Error("Parlaklık değiştirilemedi", e);
            Read(); // Çubuk gerçek değere dönsün.
        }
    }

    private static void Apply(BrightDisplay display, double level)
    {
        if (display.IsBuiltIn)
        {
            using var search = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE");
            foreach (ManagementObject screen in search.Get())
            {
                using (screen)
                    if ((string)screen["InstanceName"] == display.Id) screen.InvokeMethod("WmiSetBrightness", [1u, (byte)Math.Round(level * 100)]);
            }
            return;
        }
        EachExternal((id, number, handle) =>
        {
            if (id == display.Id && NativeMethods.GetMonitorBrightness(handle, out var min, out _, out var max))
                NativeMethods.SetMonitorBrightness(handle, (uint)Math.Round(min + level * (max - min)));
        });
    }

    private static List<BrightDisplay> BuiltIn()
    {
        var found = new List<BrightDisplay>();
        try
        {
            using var search = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE");
            foreach (ManagementObject screen in search.Get())
                using (screen) found.Add(new BrightDisplay((string)screen["InstanceName"], "Ekran", true, (byte)screen["CurrentBrightness"] / 100.0));
        }
        catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            // Masaüstü bilgisayarda bu bilgi yoktur.
        }
        return found;
    }

    private static List<BrightDisplay> External()
    {
        var found = new List<BrightDisplay>();
        EachExternal((id, number, handle) =>
        {
            if (NativeMethods.GetMonitorBrightness(handle, out var min, out var now, out var max) && max > min)
                found.Add(new BrightDisplay(id, $"Ekran {number}", false, Math.Clamp((now - min) / (double)(max - min), 0, 1)));
        });
        return found;
    }

    private static void EachExternal(Action<string, int, nint> use)
    {
        var monitors = new List<nint>();
        NativeMethods.EnumDisplayMonitors(0, 0, (handle, _, _, _) =>
        {
            monitors.Add(handle);
            return true;
        }, 0);
        for (var i = 0; i < monitors.Count; i++)
        {
            if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(monitors[i], out var count) || count == 0) continue;
            var devices = new NativeMethods.PHYSICAL_MONITOR[count];
            if (!NativeMethods.GetPhysicalMonitorsFromHMONITOR(monitors[i], count, devices)) continue;
            for (var j = 0; j < devices.Length; j++)
            {
                try { use($"{i}:{j}", i + 1, devices[j].Handle); }
                finally { NativeMethods.DestroyPhysicalMonitor(devices[j].Handle); }
            }
        }
    }
}
