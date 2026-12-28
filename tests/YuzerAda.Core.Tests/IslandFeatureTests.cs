using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Collections;
using YuzerAda.Core.Display;
using YuzerAda.Core.Island;
using YuzerAda.Core.Layout;
using YuzerAda.Core.Notifications;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class IslandFeatureTests
{
    private readonly FakeTimeProvider _time = new();

    [Theory]
    [InlineData(AutoHideMode.Never, true, 60, false, false)]
    [InlineData(AutoHideMode.WhenMaximized, false, 60, false, false)]
    [InlineData(AutoHideMode.WhenMaximized, true, 60, false, true)]
    [InlineData(AutoHideMode.Always, false, 60, false, true)]
    [InlineData(AutoHideMode.Always, false, 1, false, false)]
    [InlineData(AutoHideMode.Always, true, 60, true, false)]
    public void AutoHide_Rules(AutoHideMode mode, bool maximized, double idleSeconds, bool active, bool hidden) =>
        Assert.Equal(hidden, AutoHide.ShouldHide(mode, maximized, active, TimeSpan.FromSeconds(idleSeconds)));

    [Fact]
    public void RemoveSticky_WithdrawsOnlyThatApp()
    {
        var state = new IslandState(_time, new CountdownTimer(_time));
        state.ShowMessage(new IslandMessage("Süre takibi", "3 gün", "", Sticky: true));
        state.ShowMessage(new IslandMessage("Hatırlatma", "Toplantı", "", Sticky: true));
        state.ShowMessage(new IslandMessage("Süre takibi", "yarın", "", Sticky: true));

        state.RemoveSticky("Süre takibi");
        Assert.Equal("Toplantı", state.CurrentMessage?.Title);
        state.DismissMessage();
        Assert.Null(state.CurrentMessage);
    }

    [Fact]
    public void StickyMessage_StaysUntilDismissed_ButLetsNewOnesThrough()
    {
        var state = new IslandState(_time, new CountdownTimer(_time));
        state.ShowMessage(new IslandMessage("Hatırlatma", "Toplantı", "", Sticky: true));
        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal("Toplantı", state.CurrentMessage?.Title);

        foreach (var t in (string[])["1", "2", "3", "4"]) state.ShowMessage(new IslandMessage("Posta", t, ""));
        Assert.Equal("2", state.CurrentMessage?.Title);
        for (var i = 0; i < 3; i++)
        {
            _ = state.CurrentMessage;
            _time.Advance(IslandState.MessageDuration);
        }
        Assert.Equal("Toplantı", state.CurrentMessage?.Title);

        state.ClearMessages();
        Assert.Equal("Toplantı", state.CurrentMessage?.Title);
        state.DismissMessage();
        Assert.Null(state.CurrentMessage);
    }

    [Fact]
    public void Timer_Add_ExtendsRunningAndPaused_IgnoresInactive()
    {
        var timer = new CountdownTimer(_time);
        timer.Add(TimeSpan.FromMinutes(1));
        Assert.False(timer.IsActive);

        timer.Start(TimeSpan.FromMinutes(5));
        timer.Add(TimeSpan.FromMinutes(1));
        Assert.Equal(TimeSpan.FromMinutes(6), timer.Remaining);
        timer.Pause();
        timer.Add(TimeSpan.FromMinutes(1));
        Assert.True(timer.IsPaused);
        Assert.Equal(TimeSpan.FromMinutes(7), timer.Remaining);
    }

    [Fact]
    public void Clipboard_NewestFirst_NoDuplicates_Limited()
    {
        var c = new ClipboardHistory();
        foreach (var i in Enumerable.Range(1, 35)) c.Add($"metin {i}");
        c.Add("metin 20");
        c.Add("   \n");

        Assert.Equal(30, c.Items.Count);
        Assert.Equal(["metin 20", "metin 35"], c.Items.Take(2));
        Assert.Single(c.Items, "metin 20");
        c.Remove("metin 20");
        Assert.Equal("metin 35", c.Items[0]);
        c.Clear();
        Assert.Empty(c.Items);
    }

    [Fact]
    public void Clipboard_IgnoresHugeText()
    {
        var c = new ClipboardHistory();
        c.Add(new string('a', 200_001));
        Assert.Empty(c.Items);
    }

    [Fact]
    public void Shelf_AddsOnce_CaseInsensitive_NewestFirst()
    {
        List<string> shelf = [@"C:\a.txt"];
        Assert.True(Shelf.Add(shelf, [@"C:\b.txt", @"c:\A.TXT"]));
        Assert.Equal([@"C:\b.txt", @"C:\a.txt"], shelf);
        Assert.False(Shelf.Add(shelf, [@"C:\B.txt"]));
    }

    [Theory]
    [InlineData(false, true, false, false, false, "izni kapalı")]
    [InlineData(true, false, false, false, false, "Windows bildirimleri kapalı")]
    [InlineData(true, true, false, false, false, "ulaşmadı")]
    [InlineData(true, true, true, true, false, "Rahatsız Etmeyin")]
    [InlineData(true, true, true, true, true, "o programın")]
    [InlineData(true, true, true, false, false, "o programın")]
    public void Diagnosis_NamesFirstProblem(bool access, bool windowsOn, bool received, bool dnd, bool ignoreDnd, string expected) =>
        Assert.Contains(expected, NotificationDiagnosis.Explain(access, windowsOn, received, dnd, ignoreDnd));

    [Theory]
    [InlineData(59, "0 dk")]
    [InlineData(3_660, "1 sa 1 dk")]
    [InlineData(180_000, "2 gün 2 sa")]
    public void Uptime_IsShort(double seconds, string expected) =>
        Assert.Equal(expected, Format.Uptime(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(65, "1:05")]
    [InlineData(3_605, "1:00:05")]
    [InlineData(-3, "0:00")]
    public void Track_Position(double seconds, string expected) =>
        Assert.Equal(expected, Format.Track(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Box_Overlaps_NotWhenOnlyTouching()
    {
        var box = new Box(0, 0, 10, 10);
        Assert.True(box.Overlaps(new Box(9, 9, 10, 10)));
        Assert.False(box.Overlaps(new Box(10, 0, 10, 10)));
        Assert.False(box.Overlaps(new Box(0, 20, 10, 10)));
    }
}
