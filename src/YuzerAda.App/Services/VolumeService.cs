using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace YuzerAda.App.Services;

/// <summary>Varsayılan hoparlörün ya da mikrofonun düzeyini izler; aygıt değişince yenisine bağlanır.</summary>
public sealed class VolumeService(DataFlow flow = DataFlow.Render) : IMMNotificationClient, IDisposable
{
    // Görüşme programları "iletişim" mikrofonunu kullanır.
    private readonly Role _role = flow == DataFlow.Capture ? Role.Communications : Role.Multimedia;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _device;
    private AudioEndpointVolume? _volume;
    private (int Percent, bool Muted) _last;
    private bool _silenced; // Kullanıcı mikrofonu adadan kapattı; sonra takılan mikrofon da kapalı başlar.

    /// <summary>Seviye (0..1) ve sessiz durumu; UI iş parçacığında çalışır.</summary>
    public event Action<double, bool>? Changed;

    public bool IsAvailable => _volume is not null;
    public double Level => _last.Percent / 100.0;
    public bool IsMuted => _last.Muted;

    public void SetLevel(double level)
    {
        var opened = false;
        Control(v =>
        {
            v.MasterVolumeLevelScalar = (float)Math.Clamp(level, 0, 1);
            if (!v.Mute) return;
            v.Mute = false;
            opened = true;
        });
        if (!opened) return;
        _silenced = false;
        if (flow == DataFlow.Capture) MuteAll(false);
    }

    public void ToggleMute()
    {
        var mute = !IsMuted;
        Control(v => v.Mute = mute);
        _silenced = mute;
        if (flow == DataFlow.Capture) MuteAll(mute);
    }

    /// <summary>Görüşme programında başka bir mikrofon seçiliyse o da susmalı.</summary>
    private void MuteAll(bool mute)
    {
        try
        {
            if (_enumerator is null) return;
            foreach (var device in _enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
            {
                // Sorunlu bir aygıt kalan mikrofonların susmasını engellemesin.
                AudioEndpointVolume? volume = null;
                try
                {
                    volume = device.AudioEndpointVolume;
                    volume.Mute = mute;
                    device.Dispose();
                }
                catch (Exception e)
                {
                    Log.Error("Bir mikrofon değiştirilemedi", e);
                    if (volume is not null) GC.SuppressFinalize(volume); // Detach'taki gibi.
                    GC.SuppressFinalize(device);
                }
            }
        }
        catch (Exception e)
        {
            Log.Error("Mikrofonların hepsi değiştirilemedi", e);
        }
    }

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
            if (_enumerator?.HasDefaultAudioEndpoint(flow, _role) != true) return;
            _device = _enumerator.GetDefaultAudioEndpoint(flow, _role);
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
            if (!muted) _silenced = false;
            Changed?.Invoke(level, muted);
        });
    }

    /// <summary>Mikrofon kapalıyken takılan mikrofon da kapalı başlar; Windows'un seçtiği aygıt olmasa bile.</summary>
    private void OnDeviceArrived()
    {
        if (flow != DataFlow.Capture) return;
        _dispatcher.BeginInvoke(() =>
        {
            if (_silenced) MuteAll(true);
        });
    }

    private void OnDeviceChanged()
    {
        var before = _last.Muted;
        Attach();
        if (flow != DataFlow.Capture || _volume is null) return;
        if (_silenced && !_last.Muted)
        {
            Control(v => v.Mute = true);
            MuteAll(true);
        }
        else if (_last.Muted != before)
        {
            Changed?.Invoke(Level, _last.Muted);
        }
    }

    private static int Percent(double level) => (int)Math.Round(level * 100);

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow changed, Role role, string defaultDeviceId)
    {
        // Geri çağrı içinde aygıt açmak kilitlenebilir; UI iş parçacığına bırakılır.
        if (changed == flow && role == _role) _dispatcher.BeginInvoke(OnDeviceChanged);
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState)
    {
        if (newState == DeviceState.Active) OnDeviceArrived();
    }

    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) => OnDeviceArrived();
    void IMMNotificationClient.OnDeviceRemoved(string deviceId) { }
    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
}
