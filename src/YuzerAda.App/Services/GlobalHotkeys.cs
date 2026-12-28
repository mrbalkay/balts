using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using YuzerAda.App.Interop;
using YuzerAda.Core.Hotkeys;

namespace YuzerAda.App.Services;

/// <summary>
/// Her programın üzerinde çalışan kısayollar. Windows kısayolu pencereye ve onun iş parçacığına bağlar;
/// bu yüzden yalnızca arayüz iş parçacığından kullanılır.
/// </summary>
public sealed class GlobalHotkeys : IDisposable
{
    private const uint NoRepeat = 0x4000;
    private const uint VkToChar = 2;

    /// <summary>Uygulamaların kullanabildiği en büyük numara; yalnızca "boş mu?" yoklamasına ayrılır.</summary>
    private const int ProbeId = 0xBFFF;

    private readonly HwndSource _window = new(new HwndSourceParameters("YuzerAdaKisayollar") { ParentWindow = -3 });
    private readonly Dictionary<int, string> _ids = [];
    private readonly HashSet<HotkeyGesture> _owned = [];
    private IReadOnlyList<(string Id, HotkeyGesture Gesture)> _bindings = [];
    private int _next = 1;
    private bool _suspended, _disposed;

    /// <summary>Kısayoluna basılan eylemin kimliği.</summary>
    public event Action<string>? Pressed;

    public GlobalHotkeys() => _window.AddHook((nint _, int msg, nint wParam, nint _, ref bool _) =>
    {
        if (msg == NativeMethods.WM_HOTKEY && _ids.TryGetValue((int)wParam, out var id)) Pressed?.Invoke(id);
        return 0;
    });

    /// <summary>Bütün kayıtları yenileriyle değiştirir. Başka bir programın kullandığı için alınamayanların kimliklerini döndürür.</summary>
    public IReadOnlyList<string> Apply(IReadOnlyList<(string Id, HotkeyGesture Gesture)> bindings)
    {
        if (_disposed) return [];
        _bindings = [.. bindings];
        Lift();
        return Register();
    }

    /// <summary>Birleşim boşta mı, ya da zaten bizim mi? Bizimkini Windows'a sormak "dolu" yanıtı verirdi.</summary>
    public bool CanRegister(HotkeyGesture gesture)
    {
        if (_disposed || !gesture.IsValid) return false;
        if (_owned.Contains(gesture)) return true;
        if (!NativeMethods.RegisterHotKey(_window.Handle, ProbeId, Flags(gesture), (uint)gesture.Key)) return false;
        NativeMethods.UnregisterHotKey(_window.Handle, ProbeId);
        return true;
    }

    /// <summary>
    /// Kullanıcı yeni kısayol kaydederken bütün kayıtlar kaldırılır; yoksa bastığı tuşlar kayıt penceresine
    /// ulaşmadan bir eylemi çalıştırırdı. <see cref="Resume"/> son kısayolları yeniden kaydeder.
    /// </summary>
    public void Suspend()
    {
        if (_disposed || _suspended) return;
        _suspended = true;
        Lift();
    }

    public void Resume()
    {
        if (_disposed || !_suspended) return;
        _suspended = false;
        Register();
    }

    /// <summary>
    /// Klavye düzenine bağlı tuşun üzerinde yazan karakter (Türkçe Q klavyede 186 → "Ş"); yoksa null.
    /// Büyük harf klavyenin diline göre seçilir: Türkçe klavyede "i" tuşu "İ" görünmeli, yoksa "I" tuşuyla karışır.
    /// Klavye dili bir şey değiştirmiyorsa (İngilizce dil altına eklenmiş Türkçe düzen) kullanıcının kültürüne bakılır.
    /// </summary>
    public static string? KeyName(int virtualKey)
    {
        var layout = GetKeyboardLayout(0);
        // Üst bit ölü tuşu (´ ^ ¨ gibi) işaretler; karakter alt 16 bittedir.
        var character = (char)(MapVirtualKeyExW((uint)virtualKey, VkToChar, layout) & 0xFFFF);
        if (character == 0 || char.IsControl(character)) return null;
        var upper = char.ToUpper(character, LayoutCulture(layout));
        if (upper == char.ToUpperInvariant(character)) upper = char.ToUpper(character, CultureInfo.CurrentCulture);
        return upper.ToString();
    }

    public void Dispose()
    {
        if (_disposed) return;
        Lift();
        _disposed = true;
        _window.Dispose();
    }

    private static uint Flags(HotkeyGesture gesture) => (uint)gesture.Modifiers | NoRepeat;

    /// <summary>Klavye düzeni tanıtıcısının alt 16 biti giriş dilidir.</summary>
    private static CultureInfo LayoutCulture(nint layout)
    {
        try
        {
            return CultureInfo.GetCultureInfo((int)(layout & 0xFFFF));
        }
        catch (ArgumentException)
        {
            return CultureInfo.CurrentCulture;
        }
    }

    private void Lift()
    {
        foreach (var id in _ids.Keys) NativeMethods.UnregisterHotKey(_window.Handle, id);
        _ids.Clear();
    }

    /// <summary>
    /// Askıdayken kısayol yalnızca yoklanıp bırakılır; hangilerinin alınabildiği yine de bilinir.
    /// Numaralar her seferinde ilerler: kuyrukta bekleyen eski bir WM_HOTKEY başka bir eylemi çalıştırmasın.
    /// </summary>
    private List<string> Register()
    {
        List<string> failed = [];
        _owned.Clear();
        if (_next + _bindings.Count >= ProbeId) _next = 1;
        foreach (var (id, gesture) in _bindings)
        {
            if (!gesture.IsValid || _owned.Contains(gesture)
                || !NativeMethods.RegisterHotKey(_window.Handle, _next, Flags(gesture), (uint)gesture.Key))
            {
                failed.Add(id);
                continue;
            }
            _owned.Add(gesture);
            if (_suspended) NativeMethods.UnregisterHotKey(_window.Handle, _next);
            else _ids[_next++] = id;
        }
        return failed;
    }

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyExW(uint code, uint mapType, nint layout);

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint thread);
}
