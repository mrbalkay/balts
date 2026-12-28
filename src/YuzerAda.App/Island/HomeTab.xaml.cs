using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using YuzerAda.App.Services;
using YuzerAda.Core.Calendar;
using YuzerAda.Core.Display;
using YuzerAda.Core.Island;

namespace YuzerAda.App.Island;

public partial class HomeTab : UserControl, IIslandTab
{
    private readonly IslandContext _ctx;
    private Brush WorkBrush => (Brush)FindResource("IslandTimer");
    private Brush BreakBrush => (Brush)FindResource("IslandBreak");
    private bool _settingUp;
    private string? _focusShown;
    private Meeting? _meeting;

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
        var setup = _settingUp && !_ctx.Timer.IsActive;
        PositionRow.Visibility = When(timeline is not null && !setup);
        if (timeline is { } t)
        {
            if (!PositionBar.IsDragging) PositionBar.Value = t.Position / t.Duration;
            PositionText.Text = Format.Track(t.Position);
            DurationText.Text = Format.Track(t.Duration);
        }

        // Uzaktaki randevu burada yer tutmasın; bugünkü ve yarınki görünür.
        var now = DateTime.Now;
        _meeting = Agenda.Next(_ctx.Calendar.Meetings ?? [], now) is { } next && next.Start.Date <= now.Date.AddDays(1) ? next : null;
        MeetingRow.Visibility = When(_meeting is not null && timeline is null && !setup);
        MeetingTitle.Text = _meeting?.Title;
        MeetingWhen.Text = _meeting is null ? "" : Agenda.When(_meeting, now);

        var timer = _ctx.Timer;
        var pomodoro = _ctx.Pomodoro.Phase;
        FocusRow.Visibility = When(setup || (pomodoro != PomodoroPhase.Off && timeline is null && _meeting is null));
        if (FocusRow.Visibility == Visibility.Visible) ShowFocus(now);
        TimerDone.Visibility = When(_ctx.State.IsTimerFinished && !timer.IsActive && !setup);
        TimerPresets.Visibility = When(!timer.IsActive && !setup);
        PomodoroSetup.Visibility = When(setup);
        LongPresets.Visibility = When(!_ctx.State.IsTimerFinished); // "Süre doldu" yazısına yer açar.
        TimerIcon.Visibility = When(!timer.IsActive && !setup);
        TimerControls.Visibility = When(timer.IsActive);
        TimerText.Text = Format.Countdown(timer.Remaining);
        PauseButton.Content = timer.IsPaused ? "\uE768" : "\uE769";

        // Döngüdeyken hangi evrede olunduğu yazar; süre eklemenin yerini evre atlama alır.
        var looping = pomodoro != PomodoroPhase.Off;
        PhaseText.Visibility = SkipButton.Visibility = When(looping);
        AddThree.Visibility = AddFive.Visibility = When(!looping);
        PhaseText.Text = pomodoro == PomodoroPhase.Break ? "Mola" : $"{_ctx.Pomodoro.Round}. tur";
        PhaseText.Foreground = TimerText.Foreground = pomodoro == PomodoroPhase.Break ? BreakBrush : WorkBrush;
        WorkText.Text = _ctx.Settings.Island.PomodoroWork.ToString();
        BreakText.Text = _ctx.Settings.Island.PomodoroBreak.ToString();

        VolumeRow.Visibility = When(_ctx.Volume.IsAvailable && !setup); // Ayar satırı bütün genişliği kullanır.
        MuteButton.Content = _ctx.Volume.IsMuted ? "\uE74F" : "\uE767";
        if (!VolumeBar.IsDragging) VolumeBar.Value = _ctx.Volume.IsMuted ? 0 : _ctx.Volume.Level;
    }

    private void ShowFocus(DateTime now)
    {
        var week = FocusLog.Week(_ctx.Settings.Focus, now);
        var signature = $"{now:d}|" + string.Join('|', week.Select(d => $"{d.Date:d}:{d.Day.Rounds}:{d.Day.Minutes}"));
        if (signature == _focusShown) return;
        _focusShown = signature;
        var today = FocusLog.On(_ctx.Settings.Focus, now);
        var total = week.Sum(d => d.Day.Rounds);
        FocusText.Text = total == 0 ? "Biten çalışma turların burada sayılır"
            : $"{FocusLog.Text("Bugün", today.Rounds, today.Minutes)}   ·   {FocusLog.Text("Bu hafta", total, week.Sum(d => d.Day.Minutes))}";
        FocusBars.Visibility = When(total > 0);
        FocusBars.Children.Clear();
        var most = Math.Max(1, week.Max(d => d.Day.Minutes));
        foreach (var (date, day) in week)
        {
            var bar = new Border
            {
                Width = 6, Height = day.Rounds == 0 ? 3 : 5 + 15.0 * day.Minutes / most, CornerRadius = new CornerRadius(2),
                Margin = new Thickness(0, 0, 3, 0), VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = FocusLog.Text(date.ToString("dddd", Format.Turkish) + ":", day.Rounds, day.Minutes),
            };
            bar.SetResourceReference(Border.BackgroundProperty, day.Rounds == 0 ? "IslandTrack" : date == now.Date ? "IslandTimer" : "IslandMuted");
            FocusBars.Children.Add(bar);
        }
    }

    private static Visibility When(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private async void OnPlayPause(object sender, RoutedEventArgs e) => await _ctx.Media.PlayPauseAsync();
    private async void OnNext(object sender, RoutedEventArgs e) => await _ctx.Media.NextAsync();
    private async void OnPrevious(object sender, RoutedEventArgs e) => await _ctx.Media.PreviousAsync();
    private void OnMeetingPress(object sender, MouseButtonEventArgs e) => e.Handled = true; // Adayı taşımaya başlamasın.

    private void OnMeeting(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_meeting is { } meeting) OutlookService.Open(meeting);
    }

    private void OnMute(object sender, RoutedEventArgs e) => _ctx.Volume.ToggleMute();

    private void OnStartTimer(object sender, RoutedEventArgs e)
    {
        _ctx.State.DismissTimerFinished();
        _ctx.Pomodoro.Stop(); // Tek seferlik süre döngüye girmesin.
        _ctx.Timer.Start(Minutes(sender));
        Refresh();
    }

    private void OnAddMinutes(object sender, RoutedEventArgs e)
    {
        _ctx.Timer.Add(Minutes(sender));
        Refresh();
    }

    private void OnPomodoroSetup(object sender, RoutedEventArgs e)
    {
        _settingUp = !_settingUp;
        _ctx.State.DismissTimerFinished();
        Refresh();
    }

    private void OnPomodoroStart(object sender, RoutedEventArgs e)
    {
        var island = _ctx.Settings.Island;
        _settingUp = false;
        _ctx.Save();
        _ctx.Pomodoro.Start(TimeSpan.FromMinutes(island.PomodoroWork), TimeSpan.FromMinutes(island.PomodoroBreak));
        Refresh();
    }

    private void OnSkip(object sender, RoutedEventArgs e)
    {
        _ctx.Pomodoro.Skip();
        Refresh();
    }

    private void OnWorkStep(object sender, RoutedEventArgs e) => StepWork(Step(sender));
    private void OnBreakStep(object sender, RoutedEventArgs e) => StepBreak(Step(sender));

    // Tekerlek beşer beşer gider.
    private void OnWorkWheel(object sender, MouseWheelEventArgs e) => StepWork(Math.Sign(e.Delta) * 5);
    private void OnBreakWheel(object sender, MouseWheelEventArgs e) => StepBreak(Math.Sign(e.Delta) * 5);

    private void StepWork(int by)
    {
        _ctx.Settings.Island.PomodoroWork = Math.Clamp(_ctx.Settings.Island.PomodoroWork + by, 1, 180);
        Refresh();
    }

    private void StepBreak(int by)
    {
        _ctx.Settings.Island.PomodoroBreak = Math.Clamp(_ctx.Settings.Island.PomodoroBreak + by, 1, 60);
        Refresh();
    }

    private static int Step(object button) => int.Parse((string)((FrameworkElement)button).Tag);

    private static TimeSpan Minutes(object button) => TimeSpan.FromMinutes(int.Parse((string)((Button)button).Tag));

    private void OnPauseTimer(object sender, RoutedEventArgs e)
    {
        if (_ctx.Timer.IsPaused) _ctx.Timer.Resume();
        else _ctx.Timer.Pause();
        Refresh();
    }

    private void OnCancelTimer(object sender, RoutedEventArgs e)
    {
        _ctx.Pomodoro.Stop();
        Refresh();
    }
}
