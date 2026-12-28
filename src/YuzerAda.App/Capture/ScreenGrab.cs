using ImageLockMode = System.Drawing.Imaging.ImageLockMode;
using BitmapFormat = System.Drawing.Imaging.PixelFormat;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YuzerAda.App.Interop;
using YuzerAda.Core.Layout;

namespace YuzerAda.App.Capture;

/// <summary>Ekranın o anki görüntüsü ve üstündeki pencerelerin yerleri. Bütün ölçüler fiziksel pikseldir.</summary>
internal static class ScreenGrab
{
    private const int FrameBounds = 9, Cloaked = 14;
    private static readonly HashSet<string> Desktop = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    public static BitmapSource Take(Box area)
    {
        int width = (int)area.Width, height = (int)area.Height;
        using var bitmap = new System.Drawing.Bitmap(width, height, BitmapFormat.Format32bppRgb);
        using (var g = System.Drawing.Graphics.FromImage(bitmap))
            g.CopyFromScreen((int)area.X, (int)area.Y, 0, 0, bitmap.Size);
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, BitmapFormat.Format32bppRgb);
        try
        {
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, data.Scan0, data.Stride * height, data.Stride);
            image.Freeze();
            return image;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    /// <summary>Görünen pencereler, en üstteki başta. Gölge payı çıkarılmış gerçek kenarlarıdır.</summary>
    public static IReadOnlyList<Box> Windows(nint except)
    {
        List<Box> windows = [];
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (hwnd != except && NativeMethods.IsWindowVisible(hwnd) && !NativeMethods.IsIconic(hwnd) && !IsClickThrough(hwnd) && !IsCloaked(hwnd) && !IsDesktop(hwnd)
                && Bounds(hwnd) is { Width: > 20, Height: > 20 } box) windows.Add(box);
            return true;
        }, 0);
        return windows;
    }

    /// <summary>Çalışılan pencere; masaüstündeyken ya da bizim adamızken null.</summary>
    public static Box? Foreground(nint except)
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        // Çekim adadan başlatıldıysa etkin olan adadır; altındaki programın penceresi alınır.
        if (hwnd == except) hwnd = Below();
        return hwnd == 0 || NativeMethods.IsIconic(hwnd) || IsDesktop(hwnd) ? null : Bounds(hwnd);
    }

    private static Box? Bounds(nint hwnd) =>
        NativeMethods.DwmGetWindowAttribute(hwnd, FrameBounds, out NativeMethods.RECT r, 16) == 0 || NativeMethods.GetWindowRect(hwnd, out r)
            ? new Box(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top) : null;

    /// <summary>Bizim olmayan en üstteki pencere.</summary>
    private static nint Below()
    {
        nint found = 0;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == Environment.ProcessId || !NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd) || IsClickThrough(hwnd) || IsCloaked(hwnd) || IsDesktop(hwnd)
                || ((long)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE) & (NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE)) != 0
                || Bounds(hwnd) is not { Width: > 20, Height: > 20 }) return true;
            found = hwnd;
            return false;
        }, 0);
        return found;
    }

    /// <summary>Ekranı kaplayan görünmez katmanlar (ekran kartı, açıklama araçları): fare altındakine geçer.</summary>
    private static bool IsClickThrough(nint hwnd) => ((long)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_TRANSPARENT) != 0;

    /// <summary>Başka sanal masaüstündeki ya da askıdaki uygulama penceresi "görünür" sayılır ama ekranda yoktur.</summary>
    private static bool IsCloaked(nint hwnd) => NativeMethods.DwmGetWindowAttribute(hwnd, Cloaked, out int cloaked, 4) == 0 && cloaked != 0;

    private static bool IsDesktop(nint hwnd)
    {
        var name = new StringBuilder(64);
        return NativeMethods.GetClassName(hwnd, name, name.Capacity) > 0 && Desktop.Contains(name.ToString());
    }
}
