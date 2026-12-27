using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Island;

namespace YuzerAda.Core.Tests;

public class IslandStateTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly CountdownTimer _timer;
    private readonly IslandState _state;

    public IslandStateTests()
    {
        _timer = new CountdownTimer(_time);
        _state = new IslandState(_time, _timer);
    }

    [Fact]
    public void Idle_ShowsClock() => Assert.Equal(IslandMode.Clock, _state.Mode);

    [Fact]
    public void PlayingMedia_ShowsMedia()
    {
        _state.Media = new MediaInfo("Gesi Bağları", "Barış Manço", true);
        Assert.Equal(IslandMode.Media, _state.Mode);
    }

    [Fact]
    public void PausedMedia_ShowsClock()
    {
        _state.Media = new MediaInfo("Gesi Bağları", "Barış Manço", false);
        Assert.Equal(IslandMode.Clock, _state.Mode);
    }

    [Fact]
    public void BlankTitle_IsIgnored()
    {
        _state.Media = new MediaInfo("  ", "Barış Manço", true);
        Assert.Equal(IslandMode.Clock, _state.Mode);
    }

    [Fact]
    public void ActiveTimer_WinsOverMedia()
    {
        _state.Media = new MediaInfo("Gesi Bağları", "Barış Manço", true);
        _timer.Start(TimeSpan.FromMinutes(5));
        Assert.Equal(IslandMode.Timer, _state.Mode);
    }

    [Fact]
    public void Alert_ExpiresAfter2500ms_ThenReturnsToPrevious()
    {
        _state.Media = new MediaInfo("Gesi Bağları", "Barış Manço", true);
        _state.ShowAlert(new IslandAlert("ses", "%40", 0.4));

        _time.Advance(TimeSpan.FromMilliseconds(2499));
        Assert.Equal(IslandMode.Alert, _state.Mode);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(IslandMode.Media, _state.Mode);
        Assert.Null(_state.CurrentAlert);
    }

    [Fact]
    public void NewAlert_ReplacesOldAndRestartsWindow()
    {
        _state.ShowAlert(new IslandAlert("ses", "%40", 0.4));
        _time.Advance(TimeSpan.FromMilliseconds(2000));
        _state.ShowAlert(new IslandAlert("ses", "%50", 0.5));
        _time.Advance(TimeSpan.FromMilliseconds(2000));

        Assert.Equal("%50", _state.CurrentAlert?.Text);
    }

    [Fact]
    public void TimerFinished_StaysUntilDismissed()
    {
        _state.ShowTimerFinished();
        _time.Advance(TimeSpan.FromHours(8));

        Assert.True(_state.IsTimerFinished);
        Assert.Equal(new IslandAlert("timer", "Süre doldu", null), _state.CurrentAlert);

        _state.DismissTimerFinished();
        Assert.Equal(IslandMode.Clock, _state.Mode);
    }

    [Fact]
    public void ShortAlert_CoversTimerFinished_ThenItReturns()
    {
        _state.ShowTimerFinished();
        _state.ShowAlert(new IslandAlert("ses", "%50", 0.5));
        Assert.Equal("%50", _state.CurrentAlert?.Text);

        _time.Advance(IslandState.AlertDuration);
        Assert.Equal("Süre doldu", _state.CurrentAlert?.Text);
    }
}
