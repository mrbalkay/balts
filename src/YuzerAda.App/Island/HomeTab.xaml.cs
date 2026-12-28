using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using YuzerAda.Core.Display;

namespace YuzerAda.App.Island;

public partial class HomeTab : UserControl, IIslandTab
{
    private readonly IslandContext _ctx;

    public HomeTab(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        PositionBar.Chosen += async ratio => await _ctx.Media.SeekAsync(ratio);
        VolumeBar.Chosen += _ctx.Volume.SetLevel;
    }

    public void Refresh()
    {
        var media = _ctx.State.Media is { } m && !string.IsNullOrWhiteSpace(m.Title) ? m : null;
        TitleText.Text = media?.Title ?? "Müzik çalmıyor";
        ArtistText.Text = media?.Artist;
        MediaButtons.Visibility = When(media is not null);
        PlayButton.Content = media?.IsPlaying == true ? "\uE769" : "\uE768";

        var art = media is null ? null : _ctx.Media.Art;
        ArtIcon.Visibility = When(art is null);
        if ((Art.Background as ImageBrush)?.ImageSource != art)
            Art.Background = art is null ? null : new ImageBrush(art) { Stretch = Stretch.UniformToFill };

        var timeline = media is null ? null : _ctx.Media.Timeline;
        PositionRow.Visibility = When(timeline is not null);
        if (timeline is { } t)
        {
            if (!PositionBar.IsDragging) PositionBar.Value = t.Position / t.Duration;
            PositionText.Text = Format.Track(t.Position);
            DurationText.Text = Format.Track(t.Duration);
        }

        var timer = _ctx.Timer;
        TimerDone.Visibility = When(_ctx.State.IsTimerFinished && !timer.IsActive);
        TimerPresets.Visibility = When(!timer.IsActive);
        LongPresets.Visibility = When(!_ctx.State.IsTimerFinished); // "Süre doldu" yazısına yer açar.
        TimerIcon.Visibility = When(!timer.IsActive);
        TimerControls.Visibility = When(timer.IsActive);
        TimerText.Text = Format.Countdown(timer.Remaining);
        PauseButton.Content = timer.IsPaused ? "\uE768" : "\uE769";

        VolumeRow.Visibility = When(_ctx.Volume.IsAvailable);
        MuteButton.Content = _ctx.Volume.IsMuted ? "\uE74F" : "\uE767";
        if (!VolumeBar.IsDragging) VolumeBar.Value = _ctx.Volume.IsMuted ? 0 : _ctx.Volume.Level;
    }

    private static Visibility When(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private async void OnPlayPause(object sender, RoutedEventArgs e) => await _ctx.Media.PlayPauseAsync();
    private async void OnNext(object sender, RoutedEventArgs e) => await _ctx.Media.NextAsync();
    private async void OnPrevious(object sender, RoutedEventArgs e) => await _ctx.Media.PreviousAsync();
    private void OnMute(object sender, RoutedEventArgs e) => _ctx.Volume.ToggleMute();

    private void OnStartTimer(object sender, RoutedEventArgs e)
    {
        _ctx.State.DismissTimerFinished();
        _ctx.Timer.Start(Minutes(sender));
        Refresh();
    }

    private void OnAddMinutes(object sender, RoutedEventArgs e)
    {
        _ctx.Timer.Add(Minutes(sender));
        Refresh();
    }

    private static TimeSpan Minutes(object button) => TimeSpan.FromMinutes(int.Parse((string)((Button)button).Tag));

    private void OnPauseTimer(object sender, RoutedEventArgs e)
    {
        if (_ctx.Timer.IsPaused) _ctx.Timer.Resume();
        else _ctx.Timer.Pause();
        Refresh();
    }

    private void OnCancelTimer(object sender, RoutedEventArgs e)
    {
        _ctx.Timer.Cancel();
        Refresh();
    }
}
