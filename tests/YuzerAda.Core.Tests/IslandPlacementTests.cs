using YuzerAda.Core.Layout;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class IslandPlacementTests
{
    private static readonly Box Area = new(0, 0, 1920, 1040);

    [Fact]
    public void Default_IsTopCenter()
    {
        var s = new IslandSettings();
        Assert.Equal(new Box(924, 6, 72, 28), IslandPlacement.Pill(s.X, s.Y, 72, 28, Area));
        Assert.Equal(new Box(650, 0, 620, 432), IslandPlacement.Window(s.X, s.Y, 620, 432, Area));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(0.5, 0.7)]
    [InlineData(0.13, 0.62)]
    public void EverySize_StaysInsideWindow_AndCoversTheSmallPill(double x, double y)
    {
        var window = IslandPlacement.Window(x, y, 620, 432, Area);
        var small = IslandPlacement.Pill(x, y, 72, 28, Area);
        foreach (var (w, h) in new[] { (72.0, 28.0), (580, 40), (422, 384) })
        {
            var pill = IslandPlacement.Pill(x, y, w, h, Area);
            Assert.True(pill.X >= window.X && pill.Right <= window.Right && pill.Y >= window.Y && pill.Bottom <= window.Bottom);
            // Açılınca fare adanın dışında kalmasın.
            Assert.True(pill.X <= small.X && pill.Right >= small.Right && pill.Y <= small.Y && pill.Bottom >= small.Bottom);
        }
    }

    [Fact]
    public void Drop_KeepsPlace_SnapsNearTopAndCenter()
    {
        var (x, y) = IslandPlacement.FromDrop(480, 520, Area);
        Assert.Equal((0.25, 0.5), (x, y));
        Assert.Equal((0.5, 0), IslandPlacement.FromDrop(975, 18, Area));
        Assert.Equal((0, 1), IslandPlacement.FromDrop(-50, 2000, Area));
    }

    [Fact]
    public void SmallScreen_DoesNotThrow() =>
        Assert.Equal(6, IslandPlacement.Pill(0.5, 1, 422, 384, new Box(0, 0, 400, 300)).Y);
}
