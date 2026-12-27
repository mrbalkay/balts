using System.Windows.Interop;
using YuzerAda.App.Interop;

namespace YuzerAda.App.Services;

/// <summary>Adayı her uygulamadan açan Ctrl+Shift+Boşluk.</summary>
public sealed class HotkeyService : IDisposable
{
    private const int Id = 1;
    private const uint ControlShiftNoRepeat = 0x0002 | 0x0004 | 0x4000;
    private const uint Space = 0x20;

    private readonly HwndSource _window = new(new HwndSourceParameters("YuzerAdaKisayol") { ParentWindow = -3 });

    public event Action? Pressed;

    public HotkeyService() => _window.AddHook((nint _, int msg, nint _, nint _, ref bool _) =>
    {
        if (msg == NativeMethods.WM_HOTKEY) Pressed?.Invoke();
        return 0;
    });

    /// <summary>Başka bir uygulama aynı kısayolu kullanıyorsa false döner.</summary>
    public bool Set(bool enabled)
    {
        NativeMethods.UnregisterHotKey(_window.Handle, Id);
        return !enabled || NativeMethods.RegisterHotKey(_window.Handle, Id, ControlShiftNoRepeat, Space);
    }

    public void Dispose()
    {
        Set(false);
        _window.Dispose();
    }
}
