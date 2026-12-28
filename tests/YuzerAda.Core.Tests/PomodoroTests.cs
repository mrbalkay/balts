using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Island;

namespace YuzerAda.Core.Tests;

public class PomodoroTests
{
    private static readonly TimeSpan Work = TimeSpan.FromMinutes(25);
    private static readonly TimeSpan Rest = TimeSpan.FromMinutes(5);

    private readonly FakeTimeProvider _time = new();
    private readonly CountdownTimer _timer;
    private readonly Pomodoro _pomodoro;

    public PomodoroTests()
    {
        _timer = new CountdownTimer(_time);
        _pomodoro = new Pomodoro(_timer);
    }

    /// <summary>Uygulamanın yaptığı gibi: süre dolunca sıradaki evreye geçmeyi dener.</summary>
    private bool Finish()
    {
        _time.Advance(_timer.Remaining);
        return _timer.TryConsumeFinished() && _pomodoro.Advance();
    }

    [Fact]
    public void Start_BeginsFirstWorkRound()
    {
        _pomodoro.Start(Work, Rest);
        Assert.Equal((PomodoroPhase.Work, 1, Work), (_pomodoro.Phase, _pomodoro.Round, _timer.Remaining));
    }

    [Fact]
    public void Loop_AlternatesWorkAndBreak_UntilStopped()
    {
        _pomodoro.Start(Work, Rest);

        Assert.True(Finish());
        Assert.Equal((PomodoroPhase.Break, 1, Rest), (_pomodoro.Phase, _pomodoro.Round, _timer.Remaining));
        Assert.True(Finish());
        Assert.Equal((PomodoroPhase.Work, 2, Work), (_pomodoro.Phase, _pomodoro.Round, _timer.Remaining));
        Assert.True(Finish());
        Assert.True(Finish());
        Assert.Equal((PomodoroPhase.Work, 3), (_pomodoro.Phase, _pomodoro.Round));

        _pomodoro.Stop();
        Assert.Equal(PomodoroPhase.Off, _pomodoro.Phase);
        Assert.False(_timer.IsActive);
        Assert.False(_pomodoro.Advance());
    }

    [Fact]
    public void PlainTimer_DoesNotLoop()
    {
        _timer.Start(TimeSpan.FromMinutes(3));
        Assert.False(Finish());
        Assert.False(_timer.IsActive);
    }

    [Fact]
    public void Skip_JumpsToNextPhaseNow()
    {
        _pomodoro.Start(Work, Rest);
        _time.Advance(TimeSpan.FromMinutes(2));
        _pomodoro.Skip();
        Assert.Equal((PomodoroPhase.Break, Rest), (_pomodoro.Phase, _timer.Remaining));
    }

    [Fact]
    public void Paused_StaysInPhase_AndResumes()
    {
        _pomodoro.Start(Work, Rest);
        _time.Advance(TimeSpan.FromMinutes(10));
        _timer.Pause();
        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal((PomodoroPhase.Work, TimeSpan.FromMinutes(15)), (_pomodoro.Phase, _timer.Remaining));
        _timer.Resume();
        Assert.True(Finish());
        Assert.Equal(PomodoroPhase.Break, _pomodoro.Phase);
    }

    [Fact]
    public void Restart_BeginsAgainFromRoundOne()
    {
        _pomodoro.Start(Work, Rest);
        Finish();
        Finish();
        _pomodoro.Start(TimeSpan.FromMinutes(50), TimeSpan.FromMinutes(10));
        Assert.Equal((PomodoroPhase.Work, 1, TimeSpan.FromMinutes(50)), (_pomodoro.Phase, _pomodoro.Round, _timer.Remaining));
    }

    [Theory]
    [InlineData(PomodoroPhase.Work, 2, 25, "2. tur · 25 dk çalışma")]
    [InlineData(PomodoroPhase.Break, 2, 5, "Mola · 5 dk")]
    public void Announce_SaysWhatStarts(PomodoroPhase phase, int round, int minutes, string expected) =>
        Assert.Equal(expected, Pomodoro.Announce(phase, round, TimeSpan.FromMinutes(minutes)));
}
