using YuzerAda.Core.Layout;

namespace YuzerAda.Core.Tests;

public class WidgetLayoutTests
{
    private static readonly Box Main = new(0, 0, 1920, 1040);
    private static readonly Box Left = new(-1920, 0, 1920, 1040);

    private static Box Widget(double x, double y) => new(x, y, 200, 100);

    [Fact]
    public void Snap_NearLeftEdge_LandsAt12() =>
        Assert.Equal(Widget(12, 500), WidgetLayout.Snap(Widget(20, 500), [Main], []));

    [Fact]
    public void Snap_NearBottomRight_LandsAtGap() =>
        Assert.Equal(Widget(1708, 928), WidgetLayout.Snap(Widget(1715, 920), [Main], []));

    [Fact]
    public void Snap_FarFromEdges_Unchanged() =>
        Assert.Equal(Widget(500, 500), WidgetLayout.Snap(Widget(500, 500), [Main], []));

    [Fact]
    public void Snap_AlignsToNeighbourTop() =>
        Assert.Equal(Widget(800, 300), WidgetLayout.Snap(Widget(800, 306), [Main], [Widget(500, 300)]));

    [Fact]
    public void Snap_KeepsGapBesideNeighbour() =>
        Assert.Equal(Widget(712, 300), WidgetLayout.Snap(Widget(705, 300), [Main], [Widget(500, 300)]));

    [Fact]
    public void Snap_UsesScaledGapAndThreshold() =>
        Assert.Equal(Widget(24, 500), WidgetLayout.Snap(Widget(44, 500), [Main], [], threshold: 24, gap: 24));

    [Fact]
    public void EnsureVisible_MonitorRemoved_MovesInside() =>
        Assert.Equal(Widget(1720, 300), WidgetLayout.EnsureVisible(Widget(2500, 300), [Main]));

    [Fact]
    public void EnsureVisible_NegativeMonitor_IsKept() =>
        Assert.Equal(Widget(-1500, 300), WidgetLayout.EnsureVisible(Widget(-1500, 300), [Main, Left]));

    [Fact]
    public void EnsureVisible_PartlyHidden_MovesInside() =>
        Assert.Equal(Widget(1720, 300), WidgetLayout.EnsureVisible(Widget(1900, 300), [Main]));

    [Fact]
    public void EnsureVisible_LargerThanArea_PinsTopLeft() =>
        Assert.Equal(new Box(0, 0, 3000, 2000), WidgetLayout.EnsureVisible(new Box(-300, 50, 3000, 2000), [Main]));

    [Fact]
    public void EnsureVisible_NoMonitors_Unchanged() =>
        Assert.Equal(Widget(5000, 5), WidgetLayout.EnsureVisible(Widget(5000, 5), []));
}

public class DefaultSlotTests
{
    private static readonly Box Area = new(0, 0, 1920, 1040);

    [Fact]
    public void FirstWidget_GoesTopRight() =>
        Assert.Equal(new Box(1668, 12, 240, 290), WidgetLayout.DefaultSlot(new Box(0, 0, 240, 290), Area, []));

    [Fact]
    public void NextWidget_GoesBelow() =>
        Assert.Equal(new Box(1668, 314, 240, 150),
            WidgetLayout.DefaultSlot(new Box(0, 0, 240, 150), Area, [new Box(1668, 12, 240, 290)]));

    [Fact]
    public void FullColumn_StartsNextColumn() =>
        Assert.Equal(new Box(1416, 12, 240, 150),
            WidgetLayout.DefaultSlot(new Box(0, 0, 240, 150), Area, [new Box(1668, 12, 240, 1000)]));

    [Fact]
    public void NoRoom_StaysInsideArea() =>
        Assert.Equal(new Box(48, 12, 240, 150),
            WidgetLayout.DefaultSlot(new Box(0, 0, 240, 150), new Box(0, 0, 300, 200), [new Box(48, 12, 240, 150)]));
}
