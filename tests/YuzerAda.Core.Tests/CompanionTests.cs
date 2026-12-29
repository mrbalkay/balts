using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Display;
using YuzerAda.Core.Island;

namespace YuzerAda.Core.Tests;

public class CompanionTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly CountdownTimer _timer;
    private readonly IslandState _state;

    public CompanionTests() => _state = new IslandState(_time, _timer = new CountdownTimer(_time));

    private void Play() => _state.Media = new MediaInfo("Şarkı", "Sanatçı", true);

    [Fact]
    public void OneActivity_HasNoCompanion()
    {
        Assert.Null(_state.Companion);
        Play();
        Assert.Null(_state.Companion);
        _state.Media = null;
        _timer.Start(TimeSpan.FromMinutes(1));
        Assert.Null(_state.Companion);
    }

    [Fact]
    public void TimerAndMusic_ShareTheIsland_AndSwap()
    {
        Play();
        _timer.Start(TimeSpan.FromMinutes(1));
        Assert.Equal((IslandMode.Timer, IslandMode.Media), (_state.Mode, _state.Companion));
        _state.Swap();
        Assert.Equal((IslandMode.Media, IslandMode.Timer), (_state.Mode, _state.Companion));
        _state.Swap();
        Assert.Equal((IslandMode.Timer, IslandMode.Media), (_state.Mode, _state.Companion));
    }

    [Fact]
    public void SwapIsForgotten_WhenOneOfThemEnds()
    {
        Play();
        _timer.Start(TimeSpan.FromMinutes(1));
        _state.Swap();
        _state.Media = _state.Media! with { IsPlaying = false };
        Assert.Equal((IslandMode.Timer, null), (_state.Mode, _state.Companion));
        Play();
        Assert.Equal(IslandMode.Timer, _state.Mode);
    }

    [Fact]
    public void NextCountdown_StartsInTheIsland()
    {
        Play();
        _timer.Start(TimeSpan.FromMinutes(1));
        _state.Swap();
        _timer.Cancel();
        Assert.Equal(IslandMode.Media, _state.Mode);
        _timer.Start(TimeSpan.FromMinutes(1));
        Assert.Equal((IslandMode.Timer, IslandMode.Media), (_state.Mode, _state.Companion));
    }

    [Fact]
    public void HiddenMedia_IsNotACompanion_AndNeverHidesTheTimer()
    {
        Play();
        _timer.Start(TimeSpan.FromMinutes(1));
        _state.Swap();
        _state.MediaAllowed = false;
        Assert.Equal((IslandMode.Timer, null), (_state.Mode, _state.Companion));
    }

    [Fact]
    public void NewsComesFirst_AndHidesTheCompanion()
    {
        Play();
        _timer.Start(TimeSpan.FromMinutes(1));
        _state.ShowMessage(new IslandMessage("Posta", "Konu", ""));
        Assert.Equal((IslandMode.Message, null), (_state.Mode, _state.Companion));
    }

    [Theory]
    [InlineData(3601, "61")]
    [InlineData(3600, "60")]
    [InlineData(61, "2")]
    [InlineData(60, "1")]
    [InlineData(59, "59s")]
    [InlineData(0.4, "1s")]
    [InlineData(6000, "2sa")]
    public void Bubble_IsAtMostThreeLetters(double seconds, string text) =>
        Assert.Equal(text, Format.Bubble(TimeSpan.FromSeconds(seconds)));
}
