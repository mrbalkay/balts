using System.Text;
using YuzerAda.App.Interop;

namespace YuzerAda.App.Services;

public sealed class FullscreenService
{
    private const int PresentationMode = 4;
    private const int DwmwaCloaked = 14;

    /// <summary>Adanın bulunduğu bölgede en üstte tam ekran bir pencere var mı?</summary>
    public bool IsBusy(MonitorInfo monitor)
    {
        // Tam ekran oyun durumu burada sorulmaz: sistem geneli olduğundan diğer ekrandaki oyun da adayı gizlerdi.
        if (NativeMethods.SHQueryUserNotificationState(out var state) == 0 && state == PresentationMode) return true;

        var busy = false;
        var x = monitor.Bounds.CenterX;
        var y = monitor.Bounds.Y + 20;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!IsRealWindow(hwnd) || !NativeMethods.GetWindowRect(hwnd, out var r)) return true;
            if (x < r.Left || x >= r.Right || y < r.Top || y >= r.Bottom) return true;
            busy = CoversMonitor(hwnd, r, monitor);
            return false;
        }, 0);
        return busy;
    }

    private static bool IsRealWindow(nint hwnd)
    {
        if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd)) return false;
        var ex = (long)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        if ((ex & (NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE)) != 0)
            return false;
        if (NativeMethods.DwmGetWindowAttribute(hwnd, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0)
            return false;
        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        return pid != Environment.ProcessId;
    }

    private static bool CoversMonitor(nint hwnd, NativeMethods.RECT r, MonitorInfo monitor)
    {
        var b = monitor.Bounds;
        if (r.Left > b.X || r.Top > b.Y || r.Right < b.Right || r.Bottom < b.Bottom) return false;

        // Görev çubuğu otomatik gizleniyorsa ekranı kaplayan normal pencere de tüm ekranı doldurur.
        var style = (long)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE);
        if (NativeMethods.IsZoomed(hwnd) && (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION) return false;

        var name = new StringBuilder(64);
        NativeMethods.GetClassName(hwnd, name, name.Capacity);
        return name.ToString() is not ("Progman" or "WorkerW");
    }
}
