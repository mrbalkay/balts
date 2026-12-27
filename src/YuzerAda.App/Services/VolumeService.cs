using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace YuzerAda.App.Services;

/// <summary>Varsayılan çıkış aygıtının sesini izler; aygıt değişince yenisine bağlanır.</summary>
public sealed class VolumeService : IMMNotificationClient, IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _device;
    private AudioEndpointVolume? _volume;
    private (int Percent, bool Muted) _last;

    /// <summary>Seviye (0..1) ve sessiz durumu; UI iş parçacığında çalışır.</summary>
    public event Action<double, bool>? Changed;

    public bool IsAvailable => _volume is not null;
    public double Level => _last.Percent / 100.0;
    public bool IsMuted => _last.Muted;

    public void SetLevel(double level) => Control(v =>
    {
        v.MasterVolumeLevelScalar = (float)Math.Clamp(level, 0, 1);
        if (v.Mute) v.Mute = false;
    });

    public void ToggleMute() => Control(v => v.Mute = !v.Mute);

    private void Control(Action<AudioEndpointVolume> action)
    {
        if (_volume is null) return;
        try { action(_volume); }
        catch (Exception e) { Log.Error("Ses değiştirilemedi", e); }
    }

    public void Start()
    {
        try
        {
            _enumerator = new MMDeviceEnumerator();
            _enumerator.RegisterEndpointNotificationCallback(this);
        }
        catch (Exception e)
        {
            Log.Error("Ses izleme başlatılamadı", e);
            return;
        }
        Attach();
    }

    public void Dispose()
    {
        Detach();
        try { _enumerator?.UnregisterEndpointNotificationCallback(this); }
        catch (Exception e) { Log.Error("Ses izleme kapatılamadı", e); }
        _enumerator?.Dispose();
        _enumerator = null;
    }

    private void Attach()
    {
        Detach();
        try
        {
            if (_enumerator?.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia) != true) return;
            _device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            _volume = _device.AudioEndpointVolume;
            _last = (Percent(_volume.MasterVolumeLevelScalar), _volume.Mute);
            _volume.OnVolumeNotification += OnVolume;
        }
        catch (Exception e)
        {
            Log.Error("Ses aygıtına bağlanılamadı", e);
            Detach();
        }
    }

    private void Detach()
    {
        if (_device is null) return;
        try
        {
            if (_volume is not null) _volume.OnVolumeNotification -= OnVolume;
            _device.Dispose();
        }
        catch (Exception)
        {
            // Aygıt çıkarılmış olabilir. NAudio aynı hatayı sonlandırıcıda yeniden fırlatır ve bu tüm süreci kapatır.
            if (_volume is not null) GC.SuppressFinalize(_volume);
            GC.SuppressFinalize(_device);
        }
        _volume = null;
        _device = null;
    }

    private void OnVolume(AudioVolumeNotificationData data)
    {
        var (level, muted) = ((double)data.MasterVolume, data.Muted);
        _dispatcher.BeginInvoke(() =>
        {
            var now = (Percent(level), muted);
            if (now == _last) return;
            _last = now;
            Changed?.Invoke(level, muted);
        });
    }

    private static int Percent(double level) => (int)Math.Round(level * 100);

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        // Geri çağrı içinde aygıt açmak kilitlenebilir; UI iş parçacığına bırakılır.
        if (flow == DataFlow.Render && role == Role.Multimedia) _dispatcher.BeginInvoke(Attach);
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState) { }
    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) { }
    void IMMNotificationClient.OnDeviceRemoved(string deviceId) { }
    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
}
