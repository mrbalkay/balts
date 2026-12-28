using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "yuzerada-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "settings.json");
    private SettingsStore Store => new(FilePath);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, json);
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var s = Store.Load();

        Assert.Equal(AppTheme.Dark, s.Theme);
        Assert.Equal(0.9, s.Opacity);
        Assert.Equal(Enum.GetValues<WidgetKind>(), s.Widgets.Select(w => w.Kind));
        Assert.DoesNotContain(s.Widgets, w => w.Visible); // Hepsi adanın içinde başlar.
    }

    [Fact]
    public void Load_IgnoresTheSingleEventDateOfAnEarlierBuild()
    {
        Write("""{"Tools":{"Services":["Spooler"],"EventsReadUntil":"2026-12-27T10:00:00+03:00"}}""");

        Assert.Equal(["Spooler"], Store.Load().Tools.Services);
        Assert.False(File.Exists(FilePath + ".bak"));
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var s = Store.Load();
        s.Theme = AppTheme.Light;
        s.Notes = "çğıöşü İ\nikinci satır";
        s.City = "Şanlıurfa";
        s.Latitude = 37.15;
        s.Widgets.Single(w => w.Kind == WidgetKind.Notes).X = -1500;
        Store.Save(s);

        var loaded = Store.Load();
        Assert.Equal(AppTheme.Light, loaded.Theme);
        Assert.Equal("çğıöşü İ\nikinci satır", loaded.Notes);
        Assert.Equal("Şanlıurfa", loaded.City);
        Assert.Equal(37.15, loaded.Latitude);
        Assert.Equal(-1500, loaded.Widgets.Single(w => w.Kind == WidgetKind.Notes).X);
    }

    [Fact]
    public void Load_Tools_DropsBrokenEntriesAndClampsInterval()
    {
        Write("""
            { "Tools": { "MonitorIntervalSeconds": 1,
              "Monitors": [ { "Name": "Web", "Address": "https://ornek.com" }, { "Name": "boş", "Address": " " }, null ],
              "Commands": [ { "Name": "Not", "Target": "notepad.exe" }, { "Name": "", "Target": "cmd.exe" }, { "Name": "x", "Target": "" } ],
              "Hotkeys": { "palette": "Ctrl+Alt+Space", "pomodoro": null } } }
            """);

        var tools = Store.Load().Tools;

        Assert.Equal(10, tools.MonitorIntervalSeconds);
        Assert.Equal(["https://ornek.com"], tools.Monitors.Select(m => m.Address));
        Assert.Equal(["notepad.exe"], tools.Commands.Select(c => c.Target));
        Assert.Equal("Ctrl+Alt+Space", tools.Hotkeys["palette"]);
        Assert.Equal("", tools.Hotkeys["pomodoro"]);
    }

    [Fact]
    public void Load_Tools_CapsTheListsTheAppPromisesToLimit()
    {
        var s = new AppSettings();
        s.Tools.Monitors.AddRange(Enumerable.Range(1, 200).Select(i => new MonitorTarget { Name = $"s{i}", Address = $"10.0.{i / 100}.{i % 100}" }));
        s.Tools.Commands.AddRange(Enumerable.Range(1, 500).Select(i => new QuickCommand { Name = $"k{i}", Target = $"{i}.exe" }));
        Store.Save(s);

        var tools = Store.Load().Tools;

        Assert.Equal((30, 100), (tools.Monitors.Count, tools.Commands.Count));
    }

    [Fact]
    public void Load_ForgetsHotkeysAndRecents_OfWhatWasRemoved()
    {
        // Kimlik komut satırının tamamını taşır; silinen komutun parolası dosyada kalmasın.
        var s = new AppSettings();
        s.Tools.Commands.Add(new QuickCommand { Name = "Kabuk", Target = "wt.exe" });
        s.Apps.Add(new AppShortcut { Name = "Not", Target = "notepad" });
        s.Tools.Hotkeys = new() { ["cmd:wt.exe|"] = "Ctrl+Alt+K", ["cmd:net.exe|use /user:a gizli"] = "Ctrl+Alt+Z", ["app:notepad"] = "Ctrl+Alt+N", ["palette"] = "" };
        s.Tools.Recent = ["monitor:https://x/?key=gizli", "cmd:wt.exe|", "app:silinen", "pomodoro"];
        Store.Save(s);

        var tools = Store.Load().Tools;

        Assert.Equal(["app:notepad", "cmd:wt.exe|", "palette"], tools.Hotkeys.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["cmd:wt.exe|", "pomodoro"], tools.Recent);
    }

    [Fact]
    public void Load_IslandHotkeyFromOldVersion_BecomesABinding()
    {
        Write("{ \"Island\": { \"Hotkey\": true } }");

        var s = Store.Load();

        // Eski sürümde açılmış Ctrl+Shift+Boşluk, yeni kısayol listesine taşınır; sonradan kaldırılırsa geri gelmez.
        Assert.Equal("Ctrl+Shift+Space", s.Tools.Hotkeys["island"]);
        Assert.False(s.Island.Hotkey);
    }

    [Fact]
    public void Load_IslandHotkeyNeverTurnedOn_StaysUnbound() => Assert.DoesNotContain("island", Store.Load().Tools.Hotkeys.Keys);

    [Fact]
    public void Load_OldFileWithoutTools_GetsEmptyTools()
    {
        Write("{ \"Tools\": null }");

        var tools = Store.Load().Tools;

        Assert.Empty(tools.Monitors);
        Assert.Empty(tools.Commands);
        Assert.Empty(tools.Hotkeys);
        Assert.Empty(tools.Recent);
        Assert.Equal(30, tools.MonitorIntervalSeconds);
    }

    [Theory]
    [InlineData("{ \"Notes\": \"yar")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"Theme\": \"Mor\" }")]
    public void Load_CorruptJson_ReturnsDefaultsAndKeepsBak(string json)
    {
        Write(json);

        Assert.Equal(0.9, Store.Load().Opacity);
        Assert.Equal(json, File.ReadAllText(FilePath + ".bak"));
    }

    [Theory]
    [InlineData("0", 0.3)]
    [InlineData("7", 1.0)]
    [InlineData("0.6", 0.6)]
    public void Load_OpacityOutOfRange_IsClamped(string value, double expected)
    {
        Write($"{{ \"Opacity\": {value} }}");
        Assert.Equal(expected, Store.Load().Opacity);
    }

    [Fact]
    public void Load_MissingWidgetKind_IsAdded()
    {
        Write("{ \"Widgets\": [ { \"Kind\": \"Notes\", \"Visible\": true, \"X\": 5, \"Y\": 6 } ] }");

        var s = Store.Load();
        Assert.Equal(8, s.Widgets.Count);
        Assert.Equal(5, s.Widgets.Single(w => w.Kind == WidgetKind.Notes).X);
    }

    [Fact]
    public void Load_NullCollections_AreRepaired()
    {
        Write("{ \"Widgets\": null, \"Notes\": null }");

        var s = Store.Load();
        Assert.Equal(8, s.Widgets.Count);
        Assert.Equal("", s.Notes);
    }

    [Fact]
    public void Save_CreatesDirectory()
    {
        Store.Save(new AppSettings());

        Assert.True(File.Exists(FilePath));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Load_SecondCorruption_KeepsFirstBackup()
    {
        Write("{ \"Notes\": \"ilk");
        Store.Load();
        Write("{ \"Notes\": \"ikinci");
        Store.Load();

        var backups = Directory.GetFiles(_dir, "*.bak").Select(File.ReadAllText).Order();
        Assert.Equal(["{ \"Notes\": \"ikinci", "{ \"Notes\": \"ilk"], backups);
    }

    [Fact]
    public void Load_UnknownEnumNumbers_AreRepaired()
    {
        Write("{ \"Theme\": 7, \"Notes\": \"kalsın\", \"Widgets\": [ { \"Kind\": 9, \"Visible\": true } ] }");

        var s = Store.Load();
        Assert.Equal(AppTheme.Dark, s.Theme);
        Assert.Equal("kalsın", s.Notes);
        Assert.Equal(Enum.GetValues<WidgetKind>(), s.Widgets.Select(w => w.Kind));
    }

    [Theory]
    [InlineData("{ }")]
    [InlineData("{ \"Notifications\": null }")]
    [InlineData("{ \"Notifications\": { \"Apps\": null } }")]
    public void Load_OldFile_GetsNotificationDefaults(string json)
    {
        Write(json);

        var n = Store.Load().Notifications;
        Assert.True(n.Enabled);
        Assert.False(n.SenderOnly);
        Assert.Empty(n.Apps);
    }

    [Fact]
    public void Load_BadIslandAndLists_AreRepaired()
    {
        Write("{ \"Island\": null, \"WidgetScale\": 40, \"Shelf\": [null, \"C:/a\"], \"Todos\": [null], \"MoreNotes\": null }");

        var s = Store.Load();
        Assert.Equal(AutoHideMode.Never, s.Island.AutoHide);
        Assert.True(s.Island.ClipboardHistory);
        Assert.Equal(2, s.WidgetScale);
        Assert.Equal(["C:/a"], s.Shelf);
        Assert.Empty(s.Todos);
        Assert.Empty(s.MoreNotes);
    }
}
