using YuzerAda.Core.Motion;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class SpringTests
{
    private const double Frame = 1.0 / 60;

    private static (double Peak, double Seconds) Run(Spring spring)
    {
        var (peak, frames) = (spring.Value, 0);
        while (spring.Step(Frame) && frames < 600) (peak, frames) = (Math.Max(peak, spring.Value), frames + 1);
        return (peak, frames * Frame);
    }

    [Fact]
    public void Calm_ReachesTargetWithoutOvershoot()
    {
        var spring = new Spring(0, 0.1);
        spring.To(400, damping: 1, response: 0.3);
        var (peak, seconds) = Run(spring);
        Assert.Equal(400, spring.Value);
        Assert.True(peak <= 400);
        Assert.InRange(seconds, 0.2, 0.7);
    }

    [Fact]
    public void Lively_OvershootsOnlyAFewPixels()
    {
        var spring = new Spring(0, 0.1);
        spring.To(400, damping: 0.8, response: 0.35);
        Assert.InRange(Run(spring).Peak, 401, 408);
        Assert.Equal(400, spring.Value);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0.8)]
    public void OneLongFrame_EqualsManyShortOnes(double damping)
    {
        var (one, many) = (new Spring(10, 0.001), new Spring(10, 0.001));
        one.To(200, damping, 0.4);
        many.To(200, damping, 0.4);
        one.Step(0.1);
        for (var i = 0; i < 100; i++) many.Step(0.001);
        Assert.Equal(many.Value, one.Value, 6);
        Assert.Equal(many.Velocity, one.Velocity, 4);
    }

    [Fact]
    public void Retarget_KeepsPlaceAndSpeed()
    {
        var spring = new Spring(0, 0.1);
        spring.To(400, 1, 0.3);
        for (var i = 0; i < 6; i++) spring.Step(Frame);
        var (value, velocity) = (spring.Value, spring.Velocity);
        spring.To(0, 1, 0.3);
        Assert.Equal((value, velocity), (spring.Value, spring.Velocity));
        spring.Step(0.001);
        Assert.True(spring.Value > value); // Dönmeden önce kendi hızıyla biraz daha gider.
    }

    [Fact]
    public void Snap_StopsAtOnce()
    {
        var spring = new Spring(0, 0.1);
        spring.To(400, 1, 0.3);
        spring.Step(Frame);
        spring.Snap(50);
        Assert.True(spring.IsSettled);
        Assert.False(spring.Step(Frame));
        Assert.Equal(50, spring.Value);
    }

    [Fact]
    public void Kick_SwellsAndReturns()
    {
        var spring = new Spring(1, 0.002);
        spring.Kick(12, 0.8, 0.35);
        Assert.InRange(Run(spring).Peak, 1.1, 1.5);
        Assert.Equal(1, spring.Value);
    }
}

public class PointerTrailTests
{
    [Fact]
    public void Velocity_IsUnitsPerSecond()
    {
        var trail = new PointerTrail();
        for (var i = 0; i <= 10; i++) trail.Add(i * 10, i * -5, i * 10);
        var (x, y) = trail.Velocity(105);
        Assert.Equal(1000, x, 3);
        Assert.Equal(-500, y, 3);
    }

    [Fact]
    public void RestedPointer_HasNoSpeed()
    {
        var trail = new PointerTrail();
        for (var i = 0; i <= 10; i++) trail.Add(i * 10, 0, i * 10);
        Assert.Equal((0, 0), trail.Velocity(100 + PointerTrail.RestMs + 1));
    }

    [Fact]
    public void QuickTurn_ForgetsTheOldDirection()
    {
        var trail = new PointerTrail();
        for (var i = 0; i <= 10; i++) trail.Add(i * 10, 0, i * 10);
        for (var i = 1; i <= 6; i++) trail.Add(100 - i * 10, 0, 100 + i * 10);
        Assert.True(trail.Velocity(160).X < -900);
    }

    [Fact]
    public void BusyComputer_MergedMoves_StillHaveSpeed()
    {
        var trail = new PointerTrail();
        trail.Add(0, 0, 0);
        trail.Add(80, 0, 80); // Aradaki hareketler tek olayda birleşti.
        Assert.Equal(1000, trail.Velocity(90).X, 3);
    }

    [Fact]
    public void RepeatedEventsAtTheSamePlace_CountAsRest()
    {
        var trail = new PointerTrail();
        for (var i = 0; i <= 10; i++) trail.Add(i * 10, 0, i * 10);
        for (var i = 1; i <= 7; i++) trail.Add(100, 0, 100 + i * 10); // Pencere kayınca Windows aynı yeri yeniden bildirir.
        Assert.Equal((0, 0), trail.Velocity(171));
    }

    [Fact]
    public void MoveAfterALongPause_ForgetsThePause()
    {
        var trail = new PointerTrail();
        trail.Add(0, 0, 0);
        trail.Add(300, 0, 1000);
        Assert.Equal((0, 0), trail.Velocity(1001));
    }

    [Fact]
    public void OneSample_OrClearedTrail_HasNoSpeed()
    {
        var trail = new PointerTrail();
        trail.Add(5, 5, 0);
        Assert.Equal((0, 0), trail.Velocity(1));
        trail.Add(50, 5, 10);
        trail.Clear();
        Assert.Equal((0, 0), trail.Velocity(11));
    }
}

public class MomentumTests
{
    [Fact]
    public void Travel_FollowsScrollDeceleration()
    {
        Assert.Equal(99, Momentum.Travel(1000), 3);
        Assert.Equal(-99, Momentum.Travel(-1000), 3);
    }

    [Fact]
    public void SlowRelease_IsNotAThrow()
    {
        Assert.False(Momentum.IsThrow(300, 300));
        Assert.True(Momentum.IsThrow(0, -900));
    }

    [Fact]
    public void FluidMotion_IsOnByDefaultAndAfterReset()
    {
        var look = new LookSettings { FluidMotion = false };
        look.Reset();
        Assert.True(look.FluidMotion);
    }
}
