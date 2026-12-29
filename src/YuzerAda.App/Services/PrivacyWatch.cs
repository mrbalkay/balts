using System.Windows.Threading;
using Microsoft.Win32;
using YuzerAda.App.Interop;
using YuzerAda.Core.Privacy;

namespace YuzerAda.App.Services;

/// <summary>
/// Mikrofonu ya da kamerayı o an hangi uygulamanın kullandığını Windows'un kendi kayıtlarından okur.
/// Yoklama yapmaz; Windows kayıt değişince haber verir. Ses ve görüntüye dokunmaz.
/// </summary>
public sealed class PrivacyWatch : IDisposable
{
    private const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";
    private const uint NameChanged = 1, ValueChanged = 4, AnyThread = 0x10000000;

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly AutoResetEvent _signal = new(false);
    private RegistryKey? _store; // Üst anahtar izlenir; mikrofonun kaydı ilk kullanımda oluşabilir.
    private RegisteredWaitHandle? _wait;
    private bool _disposed;

    public IReadOnlyList<string> Microphone { get; private set; } = [];

    public IReadOnlyList<string> Camera { get; private set; } = [];

    /// <summary>UI iş parçacığında çalışır.</summary>
    public event Action? Changed;

    public void Start()
    {
        try
        {
            _store = Registry.CurrentUser.OpenSubKey(Store);
            if (_store is null) return;
            _wait = ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => _dispatcher.BeginInvoke(Read), null, Timeout.Infinite, executeOnlyOnce: false);
            Read();
        }
        catch (Exception e)
        {
            Log.Error("Mikrofon ve kamera kullanımı izlenemiyor", e);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _wait?.Unregister(null);
        _store?.Dispose();
        _signal.Dispose();
    }

    private void Read()
    {
        if (_disposed || _store is null) return;
        try
        {
            // Önce haber istenir, sonra okunur; aradaki değişiklik kaçmaz.
            _ = NativeMethods.RegNotifyChangeKeyValue(_store.Handle, true, NameChanged | ValueChanged | AnyThread, _signal.SafeWaitHandle, true);
            var (microphone, camera) = (Users(_store, "microphone"), Users(_store, "webcam"));
            if (microphone.SequenceEqual(Microphone) && camera.SequenceEqual(Camera)) return;
            (Microphone, Camera) = (microphone, camera);
            Changed?.Invoke();
        }
        catch (Exception e)
        {
            Log.Error("Mikrofon ve kamera kullanımı okunamadı", e);
        }
    }

    private static List<string> Users(RegistryKey store, string device)
    {
        using var key = store.OpenSubKey(device);
        var users = new List<string>();
        var boot = DateTime.UtcNow.AddMilliseconds(-Environment.TickCount64).AddMinutes(-2).ToFileTimeUtc();
        if (key is null) return users;
        Collect(key);
        using var desktop = key.OpenSubKey("NonPackaged");
        if (desktop is not null) Collect(desktop);
        return [.. users.Distinct().Order(StringComparer.Ordinal)];

        void Collect(RegistryKey parent)
        {
            foreach (var name in parent.GetSubKeyNames())
            {
                using var app = parent.OpenSubKey(name);
                if (app?.GetValue("LastUsedTimeStart") is long start && app.GetValue("LastUsedTimeStop") is long stop && PrivacyUse.IsActive(start, stop, boot))
                    users.Add(PrivacyUse.Name(name));
            }
        }
    }
}
