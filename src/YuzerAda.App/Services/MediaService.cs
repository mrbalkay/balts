using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;
using YuzerAda.Core.Island;

namespace YuzerAda.App.Services;

using Session = GlobalSystemMediaTransportControlsSession;
using SessionManager = GlobalSystemMediaTransportControlsSessionManager;

/// <summary>Spotify, tarayıcı ve benzeri uygulamaların Windows'a bildirdiği medyayı izler.</summary>
public sealed class MediaService
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private SessionManager? _manager;
    private Session? _session;
    private int _version;

    /// <summary>UI iş parçacığında çalışır.</summary>
    public event Action<MediaInfo?>? Changed;

    public async Task StartAsync()
    {
        try
        {
            _manager = await SessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => _dispatcher.BeginInvoke(Attach);
            Attach();
        }
        catch (Exception e)
        {
            Log.Error("Medya izleme başlatılamadı", e);
        }
    }

    /// <summary>Albüm kapağı; oynatıcı vermiyorsa null.</summary>
    public ImageSource? Art { get; private set; }

    /// <summary>Konum ve süre; oynatıcı bildirmiyorsa null.</summary>
    public (TimeSpan Position, TimeSpan Duration)? Timeline
    {
        get
        {
            try
            {
                if (_session?.GetTimelineProperties() is not { } t || t.EndTime <= t.StartTime) return null;
                var position = t.Position - t.StartTime;
                // Oynatıcılar konumu seyrek bildirir; aradaki süre eklenir.
                if (_session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    position += DateTimeOffset.Now - t.LastUpdatedTime;
                var duration = t.EndTime - t.StartTime;
                return (position < TimeSpan.Zero ? TimeSpan.Zero : position > duration ? duration : position, duration);
            }
            catch (Exception)
            {
                return null; // Oynatıcı tam bu sırada kapanabilir.
            }
        }
    }

    public Task SeekAsync(double ratio) => Send(async s =>
    {
        var t = s.GetTimelineProperties();
        var target = t.StartTime + (t.EndTime - t.StartTime) * Math.Clamp(ratio, 0, 1);
        return await s.TryChangePlaybackPositionAsync(target.Ticks);
    });

    public Task PlayPauseAsync() => Send(s => s.TryTogglePlayPauseAsync().AsTask());
    public Task NextAsync() => Send(s => s.TrySkipNextAsync().AsTask());
    public Task PreviousAsync() => Send(s => s.TrySkipPreviousAsync().AsTask());

    private void Attach()
    {
        var old = _session;
        _session = null;
        try
        {
            if (old is not null)
            {
                old.MediaPropertiesChanged -= OnMediaChanged;
                old.PlaybackInfoChanged -= OnPlaybackChanged;
            }
        }
        catch (Exception)
        {
            // Kapanan oynatıcının oturumu artık geçersizdir.
        }
        try
        {
            _session = _manager?.GetCurrentSession();
            if (_session is not null)
            {
                _session.MediaPropertiesChanged += OnMediaChanged;
                _session.PlaybackInfoChanged += OnPlaybackChanged;
            }
        }
        catch (Exception e)
        {
            Log.Error("Medya oturumu okunamadı", e);
            _session = null;
        }
        _ = RefreshAsync();
    }

    private void OnMediaChanged(Session s, MediaPropertiesChangedEventArgs e) => _dispatcher.BeginInvoke(() => _ = RefreshAsync());

    private void OnPlaybackChanged(Session s, PlaybackInfoChangedEventArgs e) => _dispatcher.BeginInvoke(() => _ = RefreshAsync());

    private async Task RefreshAsync()
    {
        // Hızlı şarkı değişiminde geç gelen eski yanıt yenisini ezmesin.
        var version = ++_version;
        MediaInfo? info = null;
        IRandomAccessStreamReference? thumbnail = null;
        try
        {
            if (_session is { } session)
            {
                var media = await session.TryGetMediaPropertiesAsync();
                var playing = session.GetPlaybackInfo()?.PlaybackStatus ==
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (media is not null)
                {
                    info = new MediaInfo(media.Title ?? "", media.Artist ?? "", playing);
                    thumbnail = media.Thumbnail;
                }
            }
        }
        catch (Exception)
        {
            // Oynatıcı tam bu sırada kapanabilir; medya yok sayılır.
        }
        if (version != _version) return;
        Changed?.Invoke(info);
        // Kapak yavaş gelebilir; şarkı adı onu beklemez.
        var art = await LoadArtAsync(thumbnail);
        if (version != _version) return;
        Art = art;
        Changed?.Invoke(info);
    }

    private static async Task<ImageSource?> LoadArtAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null) return null;
        try
        {
            using var source = await reference.OpenReadAsync();
            using var memory = new MemoryStream();
            await source.AsStreamForRead().CopyToAsync(memory);
            memory.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 128;
            image.StreamSource = memory;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null; // Kapak yoksa veya bozuksa simge gösterilir.
        }
    }

    private async Task Send(Func<Session, Task<bool>> command)
    {
        if (_session is not { } session) return;
        try { await command(session); }
        catch (Exception e) { Log.Error("Medya komutu gönderilemedi", e); }
    }
}
