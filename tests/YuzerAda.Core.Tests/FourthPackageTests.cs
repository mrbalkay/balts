using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Capture;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Health;
using YuzerAda.Core.Layout;
using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Remote;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Updates;

namespace YuzerAda.Core.Tests;

public class UptimeLogTests
{
    private static readonly TimeSpan Gap = TimeSpan.FromMinutes(3);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 28, 9, 30, 0, TimeSpan.Zero));
    private readonly MonitorTarget _target = new() { Name = "Site", Address = "https://site.com" };
    private readonly MonitorBoard _board;
    private UptimeLog _log = new();

    public UptimeLogTests()
    {
        _board = new MonitorBoard(_time);
        _board.Sync([_target]);
    }

    private DateTimeOffset Now => _time.GetUtcNow();

    private void Probe(bool ok, double ms = 20, int seconds = 30)
    {
        _time.Advance(TimeSpan.FromSeconds(seconds));
        var result = new ProbeResult(ok, TimeSpan.FromMilliseconds(ms), ok ? null : "zaman aşımı");
        _board.Report(_target, result);
        _log.Add(_board.Entries[0], result, Now, Gap);
    }

    [Fact]
    public void Summary_CountsProbes_AndAveragesOnlyAnswers()
    {
        Assert.Equal(default, _log.Summary(_target.Address, TimeSpan.FromDays(1), Now));
        Probe(true, 10); Probe(true, 30); Probe(false); Probe(true, 20);
        var day = _log.Summary("HTTPS://SITE.COM/", TimeSpan.FromDays(1), Now);
        Assert.Equal(0.75, day.Uptime);
        Assert.Equal(20, day.Latency!.Value.TotalMilliseconds);
        Assert.Equal(0, day.Outages); // Tek kayıp paket kesinti değildir.
    }

    [Fact]
    public void Outage_StartsAtTheFirstFailure_AndEndsWhenTheServerIsBack()
    {
        Probe(true); Probe(false);
        var start = Now;
        Probe(false); Probe(false); Probe(true);
        var outage = Assert.Single(_log.Outages(_target.Address));
        Assert.Equal((start, (DateTimeOffset?)Now, "zaman aşımı"), (outage.Start, outage.End, outage.Reason));
        Assert.Equal(TimeSpan.FromSeconds(90), _log.Summary(_target.Address, TimeSpan.FromDays(1), Now).Down);
    }

    [Fact]
    public void Sleep_IsNotCountedAsAnOutage()
    {
        Probe(false); Probe(false); Probe(false);
        var slept = Now;
        Probe(false, seconds: 8 * 3600);
        Assert.Equal([null, slept], _log.Outages(_target.Address).Select(o => o.End));
        Assert.Equal(Now, _log.Outages(_target.Address)[0].Start);
        Assert.Equal(TimeSpan.FromMinutes(1), _log.Summary(_target.Address, TimeSpan.FromDays(1), Now).Down);
    }

    [Fact]
    public void OneFailureBeforeSleep_DoesNotStretchTheOutageOverTheNight()
    {
        Probe(true); Probe(false);
        Probe(false, seconds: 8 * 3600);
        Assert.Equal(Now, Assert.Single(_log.Outages(_target.Address)).Start);
    }

    [Fact]
    public void TimeWithoutANetwork_IsNotAnOutage()
    {
        Probe(true);
        for (var i = 0; i < 20; i++)
        {
            _time.Advance(TimeSpan.FromMinutes(20));
            _board.Report(_target, new ProbeResult(false, TimeSpan.Zero, "ağ yok")); // Geçmişe yazılmaz.
        }
        Probe(false);
        Assert.Equal(Now, Assert.Single(_log.Outages(_target.Address)).Start);
    }

    [Fact]
    public void OldOutages_AreForgotten()
    {
        Probe(true); Probe(false); Probe(false); Probe(true);
        _time.Advance(TimeSpan.FromDays(31));
        Probe(true);
        Assert.Empty(_log.Outages(_target.Address));
    }

    [Fact]
    public void SavedLog_ClosesTheOpenOutageAtTheLastCheck_AndKeepsTheRest()
    {
        Probe(true); Probe(false); Probe(false);
        var last = Now;
        _log = UptimeLog.Load(_log.Save());
        _time.Advance(TimeSpan.FromHours(5));
        Assert.Equal(last, Assert.Single(_log.Outages(_target.Address)).End);
        Assert.Equal(1 / 3.0, _log.Summary(_target.Address, TimeSpan.FromDays(1), Now).Uptime);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{bozuk")]
    [InlineData("[]")]
    [InlineData("""{"a|0":null}""")]
    [InlineData("""{"a|0":{"Hours":null,"Outages":null}}""")]
    [InlineData("""{"a|0":{"Hours":[[1,2],null,[1,-1,0,0,0]],"Outages":[null]}}""")]
    public void Load_SurvivesBrokenFiles(string? json) => Assert.Null(UptimeLog.Load(json).Summary("a", UptimeLog.Kept, Now).Uptime);

    [Fact]
    public void Slices_CoverTheWholePeriod_OldestFirst()
    {
        Probe(true, 40); Probe(false);
        _time.Advance(TimeSpan.FromHours(2));
        Probe(true, 10);
        var slices = _log.Slices(_target.Address, 24, 1, Now);
        Assert.Equal(24, slices.Count);
        Assert.Equal((1, 0, 10), (slices[23].Ok, slices[23].Failed, slices[23].MaxMs));
        Assert.Equal((0, 0), (slices[22].Ok, slices[22].Failed));
        Assert.Equal((1, 1), (slices[21].Ok, slices[21].Failed));
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 11, 0, 0, TimeSpan.Zero), slices[23].Start);
        Assert.Equal((2, 1), (_log.Slices(_target.Address, 30, 24, Now)[29].Ok, _log.Slices(_target.Address, 30, 24, Now)[29].Failed));
    }

    [Fact]
    public void OldHoursAndRemovedServers_AreForgotten()
    {
        Probe(true);
        _time.Advance(TimeSpan.FromDays(31));
        Probe(false);
        Assert.Equal(0, _log.Summary(_target.Address, TimeSpan.FromDays(365), Now).Uptime);
        _log.Keep(["site.com"]);
        Assert.Null(_log.Summary(_target.Address, UptimeLog.Kept, Now).Uptime);
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData(1.0, "%100")]
    [InlineData(0.999999, "%99,99")]
    [InlineData(0.9987, "%99,87")]
    [InlineData(0.5, "%50")]
    [InlineData(0.0, "%0")]
    public void Percent_NeverHidesAFailure(double? value, string text) => Assert.Equal(text, UptimeText.Percent(value));

    [Fact]
    public void Report_ListsServersAndOutages_AndEscapesNames()
    {
        Probe(true); Probe(false); Probe(false); Probe(true);
        var html = UptimeText.Report(_log, [("<b>Site</b>", _target.Address), ("Yeni", "10.0.0.1")], Now, TimeZoneInfo.Utc);
        Assert.Contains("&lt;b&gt;Site&lt;/b&gt;", html);
        Assert.DoesNotContain("<b>Site", html);
        Assert.Contains("%50", html);
        Assert.Contains("zaman aşımı", html);
        Assert.Contains("<td>28.12.2026 09:31</td><td>28.12.2026 09:32</td>", html);
        Assert.Contains("<td>Yeni</td>", html);
    }

    [Fact]
    public void Line_SaysWhenItIsStillDown()
    {
        var start = new DateTimeOffset(2026, 12, 28, 11, 5, 0, TimeSpan.Zero);
        Assert.Equal("28.12 14:05 · 12 dk, sürüyor", UptimeText.Line(new Outage { Start = start }, start.AddMinutes(12), TimeZoneInfo.CreateCustomTimeZone("TR", TimeSpan.FromHours(3), "TR", "TR")));
        Assert.Equal("28.12 11:05 · 2 gün 3 sa · ulaşılamıyor", UptimeText.Line(new Outage { Start = start, End = start.AddHours(51), Reason = "ulaşılamıyor" }, start.AddDays(9), TimeZoneInfo.Utc));
    }
}

public class RemoteConnectionTests
{
    [Theory]
    [InlineData("Dosya = 10.0.0.5", RemoteKind.Rdp, "Dosya", "mstsc.exe", "/v:10.0.0.5")]
    [InlineData("SRV-DC01", RemoteKind.Rdp, "SRV-DC01", "mstsc.exe", "/v:SRV-DC01")]
    [InlineData("sunucu:3389", RemoteKind.Rdp, "sunucu", "mstsc.exe", "/v:sunucu")]
    [InlineData("sunucu:3390", RemoteKind.Rdp, "sunucu:3390", "mstsc.exe", "/v:sunucu:3390")]
    [InlineData("[::1]:3390", RemoteKind.Rdp, "[::1]:3390", "mstsc.exe", "/v:[::1]:3390")]
    [InlineData("Web = root@10.0.0.8", RemoteKind.Ssh, "Web", "cmd.exe", "/k ssh root@10.0.0.8")]
    [InlineData(@"ofis\ali@web:2222", RemoteKind.Ssh, @"ofis\ali@web:2222", "cmd.exe", @"/k ssh -p 2222 ofis\ali@web")]
    [InlineData("web:22", RemoteKind.Ssh, "web", "cmd.exe", "/k ssh web")]
    public void Read_BuildsTheCommand(string input, RemoteKind kind, string name, string target, string arguments)
    {
        var connection = RemoteConnections.Read(input, kind, out var error)!;
        var command = RemoteConnections.Command(connection);
        Assert.Equal((name, target, arguments, ""), (connection.Name, command.Target, command.Arguments, error));
    }

    [Theory]
    [InlineData("")]
    [InlineData("web & calc")]
    [InlineData("web&calc")]
    [InlineData("a|b@web")]
    [InlineData("-oX@web")]
    [InlineData("-web")]
    [InlineData("%PATH%@web")]
    [InlineData("fe80::1%12")]
    [InlineData("\"web\"")]
    [InlineData("web^")]
    [InlineData("https://web")]
    [InlineData("@web")]
    [InlineData("ali@")]
    [InlineData("web:0")]
    public void Read_RejectsAnythingWithMeaningOnACommandLine(string input)
    {
        Assert.Null(RemoteConnections.Read(input, RemoteKind.Ssh, out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Rdp_DoesNotTakeAUserName()
    {
        Assert.Null(RemoteConnections.Read("ali@sunucu", RemoteKind.Rdp, out var error));
        Assert.Contains("Windows sorar", error);
    }

    [Fact]
    public void Clean_DropsTamperedEntries_AndKeepsNames()
    {
        var clean = RemoteConnections.Clean([
            null!, new() { Name = " Web ", Kind = RemoteKind.Ssh, Host = "web", User = "root", Port = 2222 }, new() { Host = "a & calc" },
            new() { Name = "İkinci", Kind = RemoteKind.Ssh, Host = "WEB", User = "ROOT", Port = 2222 }, new() { Host = "::1", Port = 99 }, new() { Host = "x", Port = 70000 }]);
        Assert.Equal(["Web", "[::1]:99"], clean.Select(c => c.Name));
    }

    [Fact]
    public void ConnectionsAppearInThePalette_AndCannotBeAddedTwice()
    {
        var settings = new AppSettings();
        Assert.True(RemoteConnections.TryAdd(settings.Tools.Remotes, RemoteConnections.Read("Web = root@web", RemoteKind.Ssh, out _)!, out _));
        Assert.False(RemoteConnections.TryAdd(settings.Tools.Remotes, RemoteConnections.Read("Başka = root@WEB:22", RemoteKind.Ssh, out _)!, out var error));
        Assert.Equal("Bu bağlantı zaten listede.", error);
        Assert.Contains(PaletteCatalog.Build(settings), i => i is { Id: "remote:ssh:root@web", Title: "Web", Kind: PaletteKind.Remote });
    }

    [Theory]
    [InlineData("https://portal.sirket.com:8443/a", "portal.sirket.com")]
    [InlineData("10.0.0.5:445", "10.0.0.5")]
    [InlineData("bozuk adres", null)]
    public void FromMonitor_UsesOnlyTheHost(string address, string? host) => Assert.Equal(host, RemoteConnections.FromMonitor(address, RemoteKind.Rdp)?.Host);
}

public class ServerHealthTests
{
    private const string Json = """
        {"servers":[
          {"name":"srv-a","memTotal":1000,"memFree":250,"started":"2026-12-20T08:00:00Z",
           "disks":[{"name":"C:","size":1000,"free":80},{"name":"D:","size":1000,"free":900},{"name":"E:","size":0,"free":0}],
           "services":{"name":"Spooler","title":"Yazdırma"}},
          {"name":"SRV-B","error":"HRESULT 0x80070005,Microsoft... Access is denied."}]}
        """;

    [Fact]
    public void Parse_ReadsEveryRequestedServer()
    {
        var read = HealthParser.Parse("\uFEFF" + Json, ["SRV-A", "SRV-B", "SRV-C"]);
        Assert.Equal(["SRV-A", "SRV-B", "SRV-C"], read.Select(r => r.Server));
        Assert.Equal([0.92, 0.1], read[0].Disks.Select(d => Math.Round(d.Used, 4)));
        Assert.Equal(0.75, read[0].Memory);
        Assert.Equal("Yazdırma", Assert.Single(read[0].Services).Title);
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero), read[0].Started);
        Assert.StartsWith("Yetki yok", read[1].Error);
        Assert.Equal("Yanıt vermedi", read[2].Error);
        Assert.Equal("C: %92 · Bellek %75 · 1 duran", HealthText.Status(read[0]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hata!")]
    [InlineData("[]")]
    [InlineData("""{"servers":[1,null,{}]}""")]
    [InlineData("""{"servers":[{"name":"baska"}]}""")]
    public void Parse_SurvivesBrokenOutput(string? json) => Assert.Equal("Yanıt vermedi", Assert.Single(HealthParser.Parse(json, ["a"])).Error);

    private static HealthReading Reading(double used, params string[] stopped) =>
        new("srv", null, [new HealthDisk("C:", 1000, (long)(1000 * (1 - used)))], 0.5, null, [.. stopped.Select(s => new StoppedService(s, s + " hizmeti"))]);

    [Fact]
    public void FullDisk_IsAnnouncedOnce_UntilItIsClearlyEmptier()
    {
        var board = new HealthBoard();
        List<string> alerted = [];
        Assert.Empty(board.Update([Reading(0.80)], 90, alerted));
        Assert.Equal("srv C: dolmak üzere", Assert.Single(board.Update([Reading(0.90)], 90, alerted)).Title);
        Assert.Empty(board.Update([Reading(0.95)], 90, alerted));
        Assert.Empty(board.Update([Reading(0.89)], 90, alerted));
        Assert.Empty(board.Update([Reading(0.91)], 90, alerted));
        Assert.Empty(board.Update([Reading(0.70)], 90, alerted));
        Assert.Single(board.Update([Reading(0.93)], 90, alerted));
        Assert.Empty(new HealthBoard().Update([Reading(0.93)], 90, alerted)); // Yeniden açılışta.
    }

    [Fact]
    public void StoppedService_IsNewsOnlyWhenItWasRunningBefore()
    {
        var board = new HealthBoard();
        Assert.Empty(board.Update([Reading(0.1, "A")], 90, []));
        Assert.Equal(("srv: B hizmeti durdu", "Kendiliğinden başlaması gereken hizmet"), Assert.Single(board.Update([Reading(0.1, "A", "B")], 90, [])));
        Assert.Empty(board.Update([HealthReading.Failed("srv", "Yanıt vermedi")], 90, []));
        Assert.Empty(board.Update([Reading(0.1, "A", "B")], 90, []));
        Assert.Equal("srv: 2 hizmet durdu", Assert.Single(board.Update([Reading(0.1, "A", "B", "C", "D")], 90, [])).Title);
    }

    [Fact]
    public void Keep_ForgetsRemovedServers()
    {
        var board = new HealthBoard();
        List<string> alerted = ["SRV|C:", "SRV2|C:"];
        board.Update([Reading(0.95)], 90, alerted);
        board.Keep(["SRV2"], alerted);
        Assert.Null(board.Find("srv"));
        Assert.Equal(["SRV2|C:"], alerted);
    }

    [Theory]
    [InlineData("SRV-DC01", true)]
    [InlineData("srv.ofis.local", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("srv:5985", false)]
    [InlineData("srv,calc", false)]
    [InlineData("srv calc", false)]
    [InlineData("", false)]
    public void TryAdd_TakesOnlyComputerNames(string input, bool ok)
    {
        List<string> list = [];
        Assert.Equal(ok, HealthServers.TryAdd(list, input, out var error));
        Assert.Equal(ok, error.Length == 0);
        if (ok) Assert.False(HealthServers.TryAdd(list, input.ToUpperInvariant(), out _));
    }

    [Theory]
    [InlineData(1_500_000_000_000, "1,4 TB")]
    [InlineData(88_046_829_568, "82 GB")]
    [InlineData(671_088_640, "640 MB")]
    public void Size_IsShort(long bytes, string text) => Assert.Equal(text, HealthText.Size(bytes));
}

public class UpdateInfoTests
{
    private const string Source = "https://github.com/a/b/releases/download/";
    private static readonly string Hash = new('A', 64);

    private static string Json(string tag = "v0.12.0", string? digest = null, string url = Source + "v0.12.0/YuzerAda.exe", string name = "YuzerAda.exe", bool draft = false, long size = 5) =>
        JsonSerializer.Serialize(new { tag_name = tag, draft, body = " Yenilikler ", assets = new[] { new { name, digest = digest ?? "sha256:" + Hash, size, browser_download_url = url } } });

    [Fact]
    public void Read_ReturnsANewerRelease()
    {
        var update = UpdateInfo.Read(Json(), new Version(0, 11, 0, 0), Source)!;
        Assert.Equal((new Version(0, 12, 0), 5L, new string('a', 64), "Yenilikler"), (update.Version, update.Size, update.Sha256, update.Notes));
    }

    [Fact]
    public void Read_IgnoresWhatShouldNotBeInstalled()
    {
        var current = new Version(0, 12, 0, 0);
        Assert.Null(UpdateInfo.Read(Json(), current, Source));
        Assert.Null(UpdateInfo.Read(Json("v0.9.9"), current, Source));
        var old = new Version(0, 11);
        string[] bad =
        [
            Json("yeni"), Json(digest: ""), Json(digest: "sha256:12"), Json(digest: "md5:" + Hash), Json(name: "baska.exe"), Json(draft: true), Json(size: 0),
            Json(url: "http://github.com/a/b/releases/download/x"), Json(url: "https://github.com.kotu.com/x"), Json(url: Source + "../../../../kotu/c/releases/download/x.exe"),
            "", "<html>", "[]", "{}", """{"tag_name":"v9.0","assets":[1]}""",
        ];
        Assert.All(bad, json => Assert.Null(UpdateInfo.Read(json, old, Source)));
    }
}

public class SettingsBackupTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("yuzerada").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private string Path(string name) => System.IO.Path.Combine(_folder, name);

    [Fact]
    public void Backup_ComesBackWhole()
    {
        SettingsStore.Write(Path("yedek.json"), new AppSettings { Notes = "çğı", Shots = { Target = ShotTarget.File, LastRegion = [1, 2, 3, 4] }, Tools = { HealthServers = ["SRV"] } });
        var back = SettingsStore.Read(Path("yedek.json"))!;
        Assert.Equal(("çğı", ShotTarget.File, "SRV"), (back.Notes, back.Shots.Target, back.Tools.HealthServers[0]));
        Assert.Equal([1, 2, 3, 4], back.Shots.LastRegion!);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"Notes":"x"}""")]
    [InlineData("""{"Island":1,"Tools":{},"Widgets":[]}""")]
    [InlineData("MZ\0")]
    public void OtherFiles_AreRefused(string text)
    {
        File.WriteAllText(Path("x.json"), text);
        Assert.Null(SettingsStore.Read(Path("x.json")));
    }

    [Fact]
    public void BrokenNewSettings_AreRepaired()
    {
        File.WriteAllText(Path("a.json"), """
            {"Island":{},"Widgets":[],"Shots":{"Target":99,"Color":"kırmızı","Width":900,"LastRegion":[1,2,0,4]},"Updates":null,
             "Tools":{"HealthServers":["a","A","b c",null],"HealthDiskPercent":500,"Remotes":[{"Host":null}],"HealthAlerts":null}}
            """);
        var s = SettingsStore.Read(Path("a.json"))!;
        Assert.Equal((ShotTarget.Editor, "#E53935", 20.0), (s.Shots.Target, s.Shots.Color, s.Shots.Width));
        Assert.Null(s.Shots.LastRegion);
        Assert.True(s.Updates.Check);
        Assert.Equal(["a"], s.Tools.HealthServers);
        Assert.Equal((99, 0, 0), (s.Tools.HealthDiskPercent, s.Tools.Remotes.Count, s.Tools.HealthAlerts.Count));
    }
}

public class ShotTests
{
    private readonly ShotDocument _shot = new(200, 100);

    private static ShotMark Mark(ShotTool tool, params Dot[] points) => new(tool, points, "#FF0000", 4);

    [Fact]
    public void EveryStep_CanBeUndoneAndRedone()
    {
        var a = Mark(ShotTool.Arrow, new(0, 0), new(50, 0));
        _shot.Add(a);
        var moved = ShotMath.Move(a, 5, 6);
        _shot.Replace(a, moved);
        Assert.True(_shot.SetCrop(new Box(-10, 10.4, 60, 500)));
        Assert.Equal(new Box(0, 10, 50, 90), _shot.Crop);
        _shot.Remove(moved);
        Assert.Empty(_shot.Marks);
        _shot.Undo(); _shot.Undo();
        Assert.Equal(new Box(0, 0, 200, 100), _shot.Crop);
        Assert.Equal(new Dot(5, 6), _shot.Marks[0].Points[0]);
        _shot.Undo(); _shot.Undo(); _shot.Undo();
        Assert.False(_shot.CanUndo);
        _shot.Redo();
        Assert.Same(a, Assert.Single(_shot.Marks));
        _shot.Add(moved);
        Assert.False(_shot.CanRedo);
    }

    [Fact]
    public void AClick_DoesNotCrop() => Assert.False(_shot.SetCrop(new Box(20, 20, 2, 50)) || _shot.SetCrop(new Box(500, 500, 50, 50)) || _shot.CanUndo);

    [Fact]
    public void Numbers_Continue_FromTheHighest()
    {
        Assert.Equal(1, _shot.NextNumber);
        _shot.Add(Mark(ShotTool.Number, new Dot(1, 1)) with { Number = 1 });
        _shot.Add(Mark(ShotTool.Number, new Dot(1, 1)) with { Number = 2 });
        Assert.Equal(3, _shot.NextNumber);
        _shot.Undo();
        Assert.Equal(2, _shot.NextNumber);
    }

    [Fact]
    public void At_FindsTheTopmostMark_AndSeesThroughFrames()
    {
        var number = Mark(ShotTool.Number, new Dot(50, 50));
        var frame = Mark(ShotTool.Rectangle, new(100, 90), new(10, 10));
        var line = Mark(ShotTool.Line, new(0, 0), new(100, 100));
        foreach (var m in new[] { number, frame, line }) _shot.Add(m);
        Assert.Same(line, _shot.At(new Dot(31, 30), 2));
        Assert.Same(frame, _shot.At(new Dot(11, 60), 2));
        Assert.Same(number, _shot.At(new Dot(60, 45), 2));
        Assert.Null(_shot.At(new Dot(80, 30), 2));
    }

    [Fact]
    public void Ellipse_IsHitOnItsLine_NotInsideOrInTheCorner()
    {
        _shot.Add(Mark(ShotTool.Ellipse, new(0, 0), new(100, 100)));
        Assert.NotNull(_shot.At(new Dot(15, 15), 3));
        Assert.Null(_shot.At(new Dot(50, 50), 3));
    }

    [Theory]
    [InlineData(ShotTool.Rectangle, 30, -10, 30, -30)]
    [InlineData(ShotTool.Ellipse, -5, 20, -20, 20)]
    [InlineData(ShotTool.Arrow, 100, 4, 100.08, 0)]
    [InlineData(ShotTool.Line, 70, 71, 70.5, 70.5)]
    public void Constrain_SnapsToSquaresAndAngles(ShotTool tool, double x, double y, double wantX, double wantY)
    {
        var p = ShotMath.Constrain(tool, new Dot(0, 0), new Dot(x, y));
        Assert.Equal((wantX, wantY), (Math.Round(p.X, 2), Math.Round(p.Y, 2)));
    }

    [Fact]
    public void ArrowHead_PointsAtTheEnd_AndIsNeverLongerThanTheArrow()
    {
        var head = ShotMath.ArrowHead(new Dot(0, 0), new Dot(5, 0), 10);
        Assert.Equal(new Dot(5, 0), head[0]);
        Assert.Equal(0, head[1].X, 6);
        Assert.Equal(-head[1].Y, head[2].Y, 6);
        Assert.Equal(3, ShotMath.ArrowHead(new Dot(1, 1), new Dot(1, 1), 4).Count);
    }

    [Theory]
    [InlineData(300, 90, 45)]
    [InlineData(300, 18, 20)]
    [InlineData(900, 700, 64)]
    public void PixelateCell_IsLargerThanALetter(int width, int height, int cell) => Assert.Equal(cell, ShotMath.CellSize(width, height));

    [Fact]
    public void DraggingTheWidth_IsUndoneInOneStep()
    {
        var shot = new ShotDocument(100, 100);
        var mark = new ShotMark(ShotTool.Line, [new Dot(1, 1), new Dot(9, 9)], "#E53935", 4);
        shot.Add(mark);
        ShotMark five = mark with { Width = 5 }, six = mark with { Width = 6 };
        shot.Replace(mark, five);
        shot.Replace(five, six, continues: true);
        Assert.Equal(6, shot.Marks[0].Width);
        shot.Undo();
        Assert.Same(mark, Assert.Single(shot.Marks));
        shot.Redo();
        Assert.Equal(6, shot.Marks[0].Width);
    }

    [Fact]
    public void NewDefaults_DoNotTakeAKeyTheUserAlreadyChose()
    {
        (string, string)[] known = [("shot:screen", "Ctrl+PrintScreen"), ("shot:last", "Shift+PrintScreen"), ("app:x", "")];
        Dictionary<string, string> stored = new() { ["app:x"] = "Ctrl+PrintScreen" };
        Assert.True(YuzerAda.Core.Hotkeys.HotkeyMap.YieldDefaults(stored, known));
        Assert.Equal(["app:x", "shot:last"], YuzerAda.Core.Hotkeys.HotkeyMap.Effective(stored, known).Select(e => e.Id).Order());
        Assert.False(YuzerAda.Core.Hotkeys.HotkeyMap.YieldDefaults(stored, known));
    }

    [Fact]
    public void Pixelate_LeavesOneColorPerCell()
    {
        const int w = 50, h = 23;
        var pixels = new byte[w * h * 4];
        new Random(1).NextBytes(pixels);
        ShotMath.Pixelate(pixels, w, h);
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            Assert.Equal(pixels.AsSpan((y / 20 * 20 * w + x / 20 * 20) * 4, 4).ToArray(), pixels.AsSpan((y * w + x) * 4, 4).ToArray());
    }

    [Fact]
    public void FileNames_DoNotCollide()
    {
        HashSet<string> files = [];
        var at = new DateTime(2026, 12, 28, 14, 30, 5);
        for (var i = 0; i < 3; i++) files.Add(ShotFiles.Name(at, files.Contains));
        Assert.Equal(["Ekran 2026-12-28 14.30.05.png", "Ekran 2026-12-28 14.30.05 (2).png", "Ekran 2026-12-28 14.30.05 (3).png"], files);
    }

    [Fact]
    public void LastRegion_StaysOnTheScreensThatExist()
    {
        var screen = new Box(0, 0, 1920, 1080);
        Assert.Null(ShotFiles.LastRegion(new ShotSettings(), screen));
        Assert.Equal(new Box(1900, 10, 20, 50), ShotFiles.LastRegion(new ShotSettings { LastRegion = [1900, 10, 100, 50] }, screen));
        Assert.Null(ShotFiles.LastRegion(new ShotSettings { LastRegion = [2500, 10, 100, 50] }, screen));
    }

    [Fact]
    public void WindowAt_TakesTheFirst()
    {
        Box top = new(10, 10, 50, 50), back = new(0, 0, 500, 500);
        Assert.Equal(top, ShotFiles.WindowAt([top, back], new Dot(20, 20)));
        Assert.Equal(back, ShotFiles.WindowAt([top, back], new Dot(60, 60)));
        Assert.Null(ShotFiles.WindowAt([top, back], new Dot(-5, 0)));
    }
}
