using System.Windows.Threading;
using Windows.Media.Control;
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

    public Task PlayPauseAsync() => Send(s => s.TryTogglePlayPauseAsync().AsTask());
    public Task NextAsync() => Send(s => s.TrySkipNextAsync().AsTask());
    public Task PreviousAsync() => Send(s => s.TrySkipPreviousAsync().AsTask());

    private void Attach()
    {
        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnMediaChanged;
            _session.PlaybackInfoChanged -= OnPlaybackChanged;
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
        try
        {
            if (_session is { } session)
            {
                var media = await session.TryGetMediaPropertiesAsync();
                var playing = session.GetPlaybackInfo()?.PlaybackStatus ==
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (media is not null) info = new MediaInfo(media.Title ?? "", media.Artist ?? "", playing);
            }
        }
        catch (Exception)
        {
            // Oynatıcı tam bu sırada kapanabilir; medya yok sayılır.
        }
        if (version == _version) Changed?.Invoke(info);
    }

    private async Task Send(Func<Session, Task<bool>> command)
    {
        if (_session is not { } session) return;
        try { await command(session); }
        catch (Exception e) { Log.Error("Medya komutu gönderilemedi", e); }
    }
}
