using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32;
using YuzerAda.App.Interop;
using YuzerAda.Core.Layout;

namespace YuzerAda.App.Services;

/// <summary>Koordinatlar fiziksel pikseldir.</summary>
public record MonitorInfo(string Id, string Name, Box Bounds, Box WorkArea, double Scale, bool IsPrimary);

public sealed class MonitorService : IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    public event Action? Changed;

    public MonitorService() => SystemEvents.DisplaySettingsChanged += OnChanged;

    public void Dispose() => SystemEvents.DisplaySettingsChanged -= OnChanged;

    private void OnChanged(object? sender, EventArgs e) => NotifyChanged();

    /// <summary>Görev çubuğu taşınınca da çağrılır; bu, ekran ayarı olayı üretmez.</summary>
    public void NotifyChanged() => _dispatcher.BeginInvoke(() => Changed?.Invoke());

    public IReadOnlyList<MonitorInfo> All()
    {
        List<MonitorInfo> monitors = [];
        NativeMethods.EnumDisplayMonitors(0, 0, (handle, _, _, _) =>
        {
            var info = new NativeMethods.MONITORINFOEX { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>() };
            if (!NativeMethods.GetMonitorInfo(handle, ref info)) return true;
            var scale = NativeMethods.GetDpiForMonitor(handle, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
            var primary = (info.dwFlags & 1) != 0;
            var bounds = ToBox(info.rcMonitor);
            var number = info.szDevice.Replace(@"\\.\DISPLAY", "");
            var name = $"Ekran {number} ({bounds.Width:0}×{bounds.Height:0}{(primary ? ", ana ekran" : "")})";
            monitors.Add(new MonitorInfo(info.szDevice, name, bounds, ToBox(info.rcWork), scale, primary));
            return true;
        }, 0);
        return monitors;
    }

    /// <summary>Seçili monitör takılı değilse ana ekran; geçiş anında hiç ekran yoksa null.</summary>
    public MonitorInfo? Resolve(string? id)
    {
        var all = All();
        return all.FirstOrDefault(m => m.Id == id) ?? all.FirstOrDefault(m => m.IsPrimary) ?? all.FirstOrDefault();
    }

    internal static Box ToBox(NativeMethods.RECT r) => new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
}
