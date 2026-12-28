using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>Başlat menüsündeki uygulamalar ve simgeleri.</summary>
internal static class ShellApps
{
    private const int IconSize = 64;

    public static bool IsFile(string target) => Path.IsPathFullyQualified(target);

    public static Task<List<AppShortcut>> ListAsync() => OnSta(() =>
    {
        var apps = new List<AppShortcut>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        foreach (var item in shell.NameSpace("shell:AppsFolder").Items())
        {
            string name = item.Name, id = item.Path;
            // İnternet adresleri uygulama değil, kurulumların bıraktığı yardım bağlantılarıdır.
            if (name.Length > 0 && !id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) apps.Add(new AppShortcut { Name = name, Target = id });
        }
        return apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    });

    public static async Task<ImageSource?> LoadIconAsync(string target)
    {
        try { return await OnSta(() => LoadIcon(target)); }
        catch (Exception) { return null; } // Kaldırılmış uygulama; genel simge gösterilir.
    }

    private static ImageSource LoadIcon(string target)
    {
        var id = typeof(IShellItemImageFactory).GUID;
        SHCreateItemFromParsingName(IsFile(target) ? target : @"shell:AppsFolder\" + target, 0, id, out var factory);
        try
        {
            const int iconOnly = 4;
            factory.GetImage(new SIZE { Width = IconSize, Height = IconSize }, iconOnly, out var bitmap);
            try
            {
                var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally
            {
                DeleteObject(bitmap);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    private static Task<T> OnSta<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception e) { done.SetException(e); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int Width, Height;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        void GetImage(SIZE size, int flags, out nint bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string name, nint context, in Guid id, out IShellItemImageFactory item);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(nint handle);
}
