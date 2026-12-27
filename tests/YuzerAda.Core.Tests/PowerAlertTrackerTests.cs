using YuzerAda.Core.Island;

namespace YuzerAda.Core.Tests;

public class PowerAlertTrackerTests
{
    private readonly PowerAlertTracker _tracker = new();

    [Fact]
    public void FirstReading_IsOnlyBaseline() => Assert.Null(_tracker.Update(false, 15));

    [Fact]
    public void PluggingIn_And_Unplugging_Alert()
    {
        _tracker.Update(false, 50);
        Assert.Equal(new IslandAlert("charging", "Şarj oluyor", 0.5), _tracker.Update(true, 50));
        Assert.Null(_tracker.Update(true, 51));
        Assert.Equal(new IslandAlert("battery", "Pilde", 0.51), _tracker.Update(false, 51));
    }

    [Fact]
    public void LowBattery_AlertsOncePerThreshold()
    {
        _tracker.Update(false, 21);
        Assert.Equal(new IslandAlert("lowbattery", "Pil %20", 0.2), _tracker.Update(false, 20));
        Assert.Null(_tracker.Update(false, 19));
        Assert.Equal("Pil %10", _tracker.Update(false, 10)?.Text);
        Assert.Null(_tracker.Update(false, 9));
    }

    [Fact]
    public void Thresholds_ResetAfterCharging()
    {
        _tracker.Update(false, 21);
        _tracker.Update(false, 20);
        _tracker.Update(true, 40);
        _tracker.Update(false, 40);
        Assert.Equal("Pil %20", _tracker.Update(false, 20)?.Text);
    }

    [Fact]
    public void BigDrop_AlertsOnceForLowest()
    {
        _tracker.Update(false, 50);
        Assert.Equal("Pil %8", _tracker.Update(false, 8)?.Text);
        Assert.Null(_tracker.Update(false, 7));
    }

    [Fact]
    public void UnknownPercent_DoesNotAlertLow()
    {
        _tracker.Update(false, 50);
        Assert.Null(_tracker.Update(false, null));
        Assert.Equal(new IslandAlert("charging", "Şarj oluyor", null), _tracker.Update(true, null));
    }
}
