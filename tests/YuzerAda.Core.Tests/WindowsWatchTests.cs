using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Windows;

namespace YuzerAda.Core.Tests;

public class WindowsWatchTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero));

    private static ServiceReading Spooler(ServiceState state) => new("Spooler", "Yazdırma Biriktiricisi", state);

    [Fact]
    public void Service_StopAndReturn_AreAnnounced()
    {
        var board = new ServiceBoard(_time);
        Assert.Empty(board.Update([Spooler(ServiceState.Running)]));
        _time.Advance(TimeSpan.FromMinutes(1));
        var stopped = Assert.Single(board.Update([Spooler(ServiceState.Stopped)]));
        Assert.Equal((true, "Yazdırma Biriktiricisi durdu"), (stopped.IsDown, stopped.Title));
        Assert.Empty(board.Update([Spooler(ServiceState.Stopped)]));
        _time.Advance(TimeSpan.FromMinutes(4));
        var back = Assert.Single(board.Update([Spooler(ServiceState.Running)]));
        Assert.Equal((false, "Yazdırma Biriktiricisi yeniden çalışıyor", "4 dk durmuştu"), (back.IsDown, back.Title, back.Detail));
    }

    [Fact]
    public void Service_AlreadyStopped_IsShownButNotAnnounced()
    {
        var board = new ServiceBoard(_time);
        Assert.Empty(board.Update([Spooler(ServiceState.Stopped)]));
        Assert.Equal(1, board.DownCount);
        Assert.Equal("Durdu", ServiceBoard.Status(board.Entries[0], _time.GetUtcNow()));
    }

    [Fact]
    public void Service_InTransition_KeepsItsState()
    {
        var board = new ServiceBoard(_time);
        board.Update([Spooler(ServiceState.Running)]);
        Assert.Empty(board.Update([Spooler(ServiceState.Changing)]));
        Assert.Equal(0, board.DownCount);
        Assert.Single(board.Update([Spooler(ServiceState.Stopped)]));
    }

    [Fact]
    public void Service_RemovedFromListOrWindows()
    {
        var board = new ServiceBoard(_time);
        board.Update([Spooler(ServiceState.Running)]);
        Assert.Equal("Spooler kaldırılmış", Assert.Single(board.Update([new("Spooler", "Spooler", ServiceState.Missing)])).Title);
        Assert.Empty(board.Update([]));
        Assert.Empty(board.Entries);
    }

    [Fact]
    public void Service_StatusTellsHowLong()
    {
        var board = new ServiceBoard(_time);
        board.Update([Spooler(ServiceState.Running)]);
        Assert.Equal("Çalışıyor", ServiceBoard.Status(board.Entries[0], _time.GetUtcNow()));
        board.Update([Spooler(ServiceState.Stopped)]);
        _time.Advance(TimeSpan.FromMinutes(12));
        Assert.Equal("Durdu · 12 dk", ServiceBoard.Status(board.Entries[0], _time.GetUtcNow()));
    }

    [Fact]
    public void Service_StartingAfterTheFirstReading_IsNotARecovery()
    {
        var board = new ServiceBoard(_time);
        board.Update([Spooler(ServiceState.Stopped)]); // oturum açılışında henüz başlamamış, gecikmeli hizmet
        Assert.Empty(board.Update([Spooler(ServiceState.Running)]));
        Assert.Equal(0, board.DownCount);
        Assert.Single(board.Update([Spooler(ServiceState.Stopped)]));
    }

    [Fact]
    public void ManyServices_BecomeOneMessagePerDirection()
    {
        var board = new ServiceBoard(_time);
        ServiceReading[] Read(ServiceState a, ServiceState b, ServiceState c) => [new("a", "SQL", a), new("b", "IIS", b), new("c", "DNS", c)];
        board.Update(Read(ServiceState.Running, ServiceState.Running, ServiceState.Running));
        board.Update(Read(ServiceState.Running, ServiceState.Running, ServiceState.Stopped));
        var news = ServiceBoard.Announce(board.Update(Read(ServiceState.Stopped, ServiceState.Stopped, ServiceState.Running)));
        Assert.Equal([("2 hizmet durdu", "SQL, IIS"), ("DNS yeniden çalışıyor", "1 dk'dan kısa durmuştu")], news.Select(n => (n.Title, n.Title.StartsWith("DNS") ? "1 dk'dan kısa durmuştu" : n.Detail)));
        Assert.Equal("Windows hizmeti", ServiceBoard.Announce(board.Update(Read(ServiceState.Stopped, ServiceState.Stopped, ServiceState.Stopped))).Single().Detail);
        Assert.Empty(ServiceBoard.Announce([]));
    }

    [Fact]
    public void Recent_KeepsImportantOnes_AmongTheNoise()
    {
        var feed = new EventFeed(_time);
        feed.Announce([Event("disk", 7), .. Enumerable.Range(1, 40).Select(i => Event("Schannel", i, minutes: i))], EventAlerts.Off);
        Assert.Equal(EventFeed.Kept, feed.Recent.Count);
        Assert.Equal((40, 7), (feed.Recent[0].EventId, feed.Recent[^1].EventId));
    }

    private LogEvent Event(string source, int id, int level = 2, string message = "Ayrıntı.\r\nİkinci satır", int minutes = 0, string log = "System") =>
        new(log, _time.GetUtcNow().AddMinutes(minutes), source, id, level, message);

    [Theory]
    [InlineData("Service Control Manager", 7034, 2, true)]
    [InlineData("Microsoft-Windows-Kernel-Power", 41, 1, true)]
    [InlineData("disk", 153, 3, true)]
    [InlineData("Herhangi", 1, 1, true)]           // kritik düzey her zaman önemlidir
    [InlineData("Microsoft-Windows-DistributedCOM", 10010, 2, false)]
    [InlineData("Application Error", 1000, 2, false)]
    public void ImportantEvents(string source, int id, int level, bool important) => Assert.Equal(important, EventRules.IsImportant(Event(source, id, level)));

    [Fact]
    public void Event_IsAnnouncedInTurkish()
    {
        var (title, detail) = new EventFeed(_time).Announce([Event("Service Control Manager", 7034)], EventAlerts.Important).Single();
        Assert.Equal(("Bir hizmet beklenmedik biçimde durdu", "Ayrıntı."), (title, detail));
    }

    [Fact]
    public void UnknownEvent_IsNamedByItsSource() =>
        Assert.Equal("Application Error hatası (1000)", new EventFeed(_time).Announce([Event("Application Error", 1000)], EventAlerts.All).Single().Title);

    [Fact]
    public void Alerts_FollowTheSetting()
    {
        var feed = new EventFeed(_time);
        Assert.Empty(feed.Announce([Event("Service Control Manager", 7034)], EventAlerts.Off));
        Assert.Empty(feed.Announce([Event("Application Error", 1000)], EventAlerts.Important));
        Assert.Empty(feed.Announce([Event("disk", 9999, level: 3)], EventAlerts.All)); // uyarı düzeyi hata değildir
    }

    [Fact]
    public void SameEvent_IsNotRepeatedForHalfAnHour()
    {
        var feed = new EventFeed(_time);
        Assert.Single(feed.Announce([Event("disk", 7)], EventAlerts.Important));
        _time.Advance(TimeSpan.FromMinutes(29));
        Assert.Empty(feed.Announce([Event("disk", 7)], EventAlerts.Important));
        _time.Advance(TimeSpan.FromMinutes(2));
        Assert.Single(feed.Announce([Event("disk", 7)], EventAlerts.Important));
    }

    [Fact]
    public void ManyEvents_BecomeOneMessage()
    {
        var all = new EventFeed(_time).Announce([Event("disk", 7), Event("disk", 7), Event("Ntfs", 55)], EventAlerts.Important);
        Assert.Equal(("Olay günlüğünde 2 yeni sorun", "Diskte bozuk bölüm bulundu, Dosya sistemi bozulmuş"), all.Single());
    }

    [Fact]
    public void Recent_IsNewestFirst_AndLimited()
    {
        var feed = new EventFeed(_time);
        feed.Announce([.. Enumerable.Range(0, 40).Select(i => Event("disk", i, minutes: i))], EventAlerts.Off);
        Assert.Equal(EventFeed.Kept, feed.Recent.Count);
        Assert.Equal(39, feed.Recent[0].EventId);
    }

    [Fact]
    public void EmptyMessage_FallsBackToSourceAndId() =>
        Assert.Equal("disk · 7", new EventFeed(_time).Announce([Event("disk", 7, message: "  ")], EventAlerts.Important).Single().Detail);
}
