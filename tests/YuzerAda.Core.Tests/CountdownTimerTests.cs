using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Island;

namespace YuzerAda.Core.Tests;

public class CountdownTimerTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly CountdownTimer _timer;

    public CountdownTimerTests() => _timer = new CountdownTimer(_time);

    [Fact]
    public void Timer_CountsDown()
    {
        _timer.Start(TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromMinutes(2));

        Assert.True(_timer.IsActive);
        Assert.Equal(TimeSpan.FromMinutes(3), _timer.Remaining);
        Assert.False(_timer.TryConsumeFinished());
    }

    [Fact]
    public void Timer_AfterSleepPastEnd_FinishesOnce()
    {
        _timer.Start(TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromHours(8));

        Assert.Equal(TimeSpan.Zero, _timer.Remaining);
        Assert.True(_timer.TryConsumeFinished());
        Assert.False(_timer.TryConsumeFinished());
        Assert.False(_timer.IsActive);
    }

    [Fact]
    public void Timer_PauseKeepsRemaining()
    {
        _timer.Start(TimeSpan.FromMinutes(5));
        _time.Advance(TimeSpan.FromMinutes(1));
        _timer.Pause();
        _time.Advance(TimeSpan.FromHours(1));

        Assert.True(_timer.IsPaused);
        Assert.Equal(TimeSpan.FromMinutes(4), _timer.Remaining);

        _timer.Resume();
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.False(_timer.IsPaused);
        Assert.Equal(TimeSpan.FromMinutes(3), _timer.Remaining);
    }

    [Fact]
    public void Timer_Cancel_StopsWithoutFinishing()
    {
        _timer.Start(TimeSpan.FromMinutes(5));
        _timer.Cancel();
        _time.Advance(TimeSpan.FromMinutes(10));

        Assert.False(_timer.IsActive);
        Assert.False(_timer.TryConsumeFinished());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Timer_NonPositiveDuration_Throws(int seconds) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _timer.Start(TimeSpan.FromSeconds(seconds)));
}
