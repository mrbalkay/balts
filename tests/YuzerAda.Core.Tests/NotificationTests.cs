using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Island;
using YuzerAda.Core.Notifications;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class NotificationTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly CountdownTimer _timer;
    private readonly IslandState _state;

    public NotificationTests()
    {
        _timer = new CountdownTimer(_time);
        _state = new IslandState(_time, _timer);
    }

    private static IslandMessage Message(string title) => new("Outlook", title, "Konu");

    [Fact]
    public void Feed_FirstRead_IsBaseline_ThenOnlyNewIds()
    {
        var feed = new NotificationFeed();
        Assert.Empty(feed.TakeNew([1, 2]));
        Assert.Equal([5u, 3u], feed.TakeNew([1, 5, 2, 3]));
        Assert.Empty(feed.TakeNew([5, 3]));
    }

    [Fact]
    public void Feed_EmptyBaseline_StillReportsNext()
    {
        var feed = new NotificationFeed();
        Assert.Empty(feed.TakeNew([]));
        Assert.Equal([7u], feed.TakeNew([7]));
    }

    [Fact]
    public void Feed_Reset_TakesNewBaseline()
    {
        var feed = new NotificationFeed();
        feed.TakeNew([1]);
        feed.Reset();
        Assert.Empty(feed.TakeNew([1, 2, 3]));
    }

    [Fact]
    public void Text_UsesFirstLineAsTitle() =>
        Assert.Equal(new IslandMessage("Outlook", "Ayşe Yılmaz", "Toplantı notları Merhaba, ekte"),
            NotificationText.ToMessage("Outlook", ["Ayşe Yılmaz", "Toplantı notları", " Merhaba,\r\n ekte "], senderOnly: false));

    [Fact]
    public void Text_SenderOnly_HidesContent() =>
        Assert.Equal(new IslandMessage("Outlook", "Ayşe Yılmaz", "Yeni bildirim"),
            NotificationText.ToMessage("Outlook", ["Ayşe Yılmaz", "Gizli konu"], senderOnly: true));

    [Fact]
    public void Text_SkipsBlankLines_AndIgnoresEmpty()
    {
        Assert.Equal("Ayşe", NotificationText.ToMessage("Outlook", ["", " ", "Ayşe"], false)?.Title);
        Assert.Null(NotificationText.ToMessage("Outlook", ["", "  "], false));
    }

    [Fact]
    public void Message_ShowsFor5Seconds_OverTimer()
    {
        _timer.Start(TimeSpan.FromMinutes(5));
        _state.ShowMessage(Message("Ayşe"));

        _time.Advance(TimeSpan.FromMilliseconds(4999));
        Assert.Equal(IslandMode.Message, _state.Mode);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(IslandMode.Timer, _state.Mode);
    }

    [Fact]
    public void Messages_ShowInOrder_AndKeepNewestThree()
    {
        foreach (var t in (string[])["1", "2", "3", "4", "5"]) _state.ShowMessage(Message(t));

        List<string?> shown = [];
        for (var i = 0; i < 4; i++)
        {
            shown.Add(_state.CurrentMessage?.Title);
            _time.Advance(IslandState.MessageDuration);
        }
        Assert.Equal(["3", "4", "5", null], shown);
    }

    [Fact]
    public void Message_AfterLongIdle_GetsFullTime()
    {
        _state.ShowMessage(Message("1"));
        _time.Advance(TimeSpan.FromHours(1));
        _state.ShowMessage(Message("2"));
        Assert.Equal("2", _state.CurrentMessage?.Title);
        _time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal("2", _state.CurrentMessage?.Title);
    }

    [Fact]
    public void KeepMessage_RestartsTime()
    {
        _state.ShowMessage(Message("1"));
        _time.Advance(TimeSpan.FromSeconds(4));
        _state.KeepMessage();
        _time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal("1", _state.CurrentMessage?.Title);
    }

    [Fact]
    public void DismissMessage_ShowsNext_ClearRemovesAll()
    {
        _state.ShowMessage(Message("1"));
        _state.ShowMessage(Message("2"));
        _state.ShowMessage(Message("3"));
        _state.DismissMessage();
        Assert.Equal("2", _state.CurrentMessage?.Title);
        _state.ClearMessages();
        Assert.Equal(IslandMode.Clock, _state.Mode);
    }

    [Fact]
    public void VolumeAlert_CoversMessage_MessageCoversTimerFinished()
    {
        _state.ShowTimerFinished();
        _state.ShowMessage(Message("1"));
        Assert.Equal(IslandMode.Message, _state.Mode);
        _state.ShowAlert(new IslandAlert("volume", "%50", 0.5));
        Assert.Equal(IslandMode.Alert, _state.Mode);
        Assert.Equal("%50", _state.CurrentAlert?.Text);
        _time.Advance(IslandState.MessageDuration);
        Assert.Equal("Süre doldu", _state.CurrentAlert?.Text);
    }

    [Fact]
    public void Settings_SeenApps_AreRememberedOnce_AndCanBeMuted()
    {
        var s = new NotificationSettings();
        Assert.True(s.Remember("outlook", "Outlook"));
        Assert.False(s.Remember("outlook", "Outlook"));
        Assert.True(s.IsAllowed("outlook"));

        s.Apps.Single().Allowed = false;
        Assert.False(s.IsAllowed("outlook"));

        s.Enabled = false;
        s.Apps.Single().Allowed = true;
        Assert.False(s.IsAllowed("outlook"));
    }
}
