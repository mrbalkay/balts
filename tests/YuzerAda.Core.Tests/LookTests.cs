using YuzerAda.Core.Look;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class LookTests
{
    [Theory]
    [InlineData("#7AA2FF", "#7AA2FF")]
    [InlineData(" 7aa2ff ", "#7AA2FF")]
    [InlineData("#fff", "#FFFFFF")]
    [InlineData("", null)]
    [InlineData("#12345", null)]
    [InlineData("kırmızı", null)]
    [InlineData("#+12345", null)]
    [InlineData(null, null)]
    public void Color_IsParsed(string? text, string? expected) => Assert.Equal(expected, Rgb.Parse(text)?.ToString());

    [Fact]
    public void Contrast_IsTheWcagRatio()
    {
        Assert.Equal(21, Rgb.Black.Contrast(Rgb.White), 1);
        Assert.Equal(1, Rgb.White.Contrast(Rgb.White), 3);
        Assert.Equal(Rgb.White, new Rgb(0x10, 0x20, 0x40).TextColor);
        Assert.Equal(Rgb.Black, new Rgb(0xFF, 0xD1, 0x66).TextColor);
    }

    [Fact]
    public void Readable_KeepsAGoodColor_AndMovesABadOne()
    {
        var blue = Rgb.Parse("#7AA2FF")!.Value;
        Assert.Equal(blue, blue.ReadableOn(Rgb.Black));
        // Her zemin ve vurgu birleşiminde yazı okunur kalmalı.
        int[] steps = [0, 51, 102, 119, 128, 153, 204, 255];
        var colors = steps.SelectMany(r => steps.SelectMany(g => steps.Select(b => new Rgb((byte)r, (byte)g, (byte)b)))).ToList();
        foreach (var back in colors.Where((_, i) => i % 7 == 0))
        {
            Assert.True(back.TextColor.Contrast(back) >= 4.5, $"yazı {back}");
            foreach (var color in colors.Where((_, i) => i % 11 == 0))
                Assert.True(color.ReadableOn(back).Contrast(back) >= Rgb.MinContrast, $"{color} / {back}");
        }
    }

    [Fact]
    public void BuiltInLooks_AreDistinctAndValid()
    {
        Assert.Equal("Gece", LookPresets.All[0].Name);
        Assert.Equal(LookPresets.All.Count, LookPresets.All.Select(p => p.Name).Distinct().Count());
        foreach (var preset in LookPresets.All)
        {
            var look = new LookSettings();
            look.Colors = preset.Colors with { };
            look.Normalize();
            Assert.Equal(preset.Colors, look.Colors);
        }
        Assert.Equal(new LookSettings().Colors, LookPresets.All[0].Colors);
    }

    [Fact]
    public void Normalize_RepairsEverything()
    {
        var look = new LookSettings
        {
            Colors = new LookColors { Island = "bozuk", Accent = null!, Widget = "#12", TintWidgets = true }, Font = null!, IslandScale = 9, IslandOpacity = double.NaN, Corners = -4,
            Tabs = [new() { Tab = IslandTab.Tools, Visible = false }, new() { Tab = IslandTab.Tools }, new() { Tab = (IslandTab)99 }, null!, new() { Tab = IslandTab.Home, Visible = false }],
            Saved = [new() { Name = "  Ofis ", Colors = new LookColors { Island = "#102030" } }, new() { Name = "" }, null!, new() { Name = "ofis" }],
        };
        look.Normalize();
        Assert.Equal(("#000000", "#7AA2FF", null, true), (look.Colors.Island, look.Colors.Accent, look.Colors.Widget, look.Colors.TintWidgets));
        Assert.Equal(("", 1.5, 1.0, 0.0), (look.Font, look.IslandScale, look.IslandOpacity, look.Corners));
        Assert.Equal(7, look.Tabs.Count);
        Assert.Equal((IslandTab.Tools, false), (look.Tabs[0].Tab, look.Tabs[0].Visible));
        Assert.True(look.Tabs.Single(t => t.Tab == IslandTab.Home).Visible); // Ana sekme gizlenemez.
        Assert.Equal("Ofis", Assert.Single(look.Saved).Name);
    }

    [Fact]
    public void Tabs_CanBeMoved()
    {
        var look = new LookSettings();
        look.Normalize();
        Assert.True(look.Move(IslandTab.Tools, -1));
        Assert.Equal([IslandTab.Tools, IslandTab.Widgets], look.Tabs.TakeLast(2).Select(t => t.Tab));
        Assert.False(look.Move(IslandTab.Home, -1));
        Assert.False(look.Move(IslandTab.Widgets, 1));
    }

    [Fact]
    public void Save_ReplacesTheSameName_AndIsLimited()
    {
        var look = new LookSettings { Colors = new LookColors { Island = "#101010" } };
        Assert.True(look.Save("Ofis"));
        look.Colors = look.Colors with { Island = "#202020" };
        Assert.True(look.Save(" OFİS "));
        Assert.Equal("#202020", Assert.Single(look.Saved).Colors.Island);
        Assert.False(look.Save("  "));
        for (var i = 1; i < LookSettings.MaxSaved; i++) Assert.True(look.Save($"g{i}"));
        Assert.False(look.Save("fazla"));
        Assert.True(look.Save("g1"));
    }

    [Fact]
    public void Rainbow_IsOnByDefaultAndAfterReset()
    {
        var look = new LookSettings();
        Assert.True(look.Rainbow);
        look.Rainbow = false;
        look.Reset();
        Assert.True(look.Rainbow);
    }

    [Theory]
    [InlineData("timer", true)]
    [InlineData("lowbattery", true)]
    [InlineData("volume", false)]
    [InlineData("info", false)]
    public void OnlyNews_IsAWarning(string icon, bool warning) =>
        Assert.Equal(warning, new YuzerAda.Core.Island.IslandAlert(icon, "", null).IsWarning);

    [Fact]
    public void Reset_KeepsSavedLooks()
    {
        var look = new LookSettings { Font = "Arial", IslandScale = 1.3, ShowMedia = false };
        look.Save("Ofis");
        look.Move(IslandTab.Tools, -1);
        look.Reset();
        Assert.Equal(("", 1.0, true, 1), (look.Font, look.IslandScale, look.ShowMedia, look.Saved.Count));
        Assert.Equal(Enum.GetValues<IslandTab>(), look.Tabs.Select(t => t.Tab));
    }

    [Fact]
    public void Settings_RoundTrip_AndOldFilesGetDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            File.WriteAllText(path, """{"Notes":"x"}""");
            var store = new SettingsStore(path);
            var s = store.Load();
            Assert.Equal(("#000000", 7), (s.Look.Colors.Island, s.Look.Tabs.Count));
            s.Look.Colors = LookPresets.All[^1].Colors;
            s.Look.Tabs[3].Visible = false;
            store.Save(s);
            var again = store.Load();
            Assert.Equal((s.Look.Colors, false), (again.Look.Colors, again.Look.Tabs[3].Visible));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

public class HsvTests
{
    [Theory]
    [InlineData("#FF0000", 0, 1, 1)]
    [InlineData("#00FF00", 120, 1, 1)]
    [InlineData("#0000FF", 240, 1, 1)]
    [InlineData("#808080", 0, 0, 0.502)]
    [InlineData("#000000", 0, 0, 0)]
    public void Rgb_ToHsv(string hex, double h, double s, double v)
    {
        var hsv = Rgb.Parse(hex)!.Value.ToHsv();
        Assert.Equal((h, s, v), (Math.Round(hsv.H, 1), Math.Round(hsv.S, 3), Math.Round(hsv.V, 3)));
    }

    [Fact]
    public void Hsv_RoundTrips()
    {
        for (var i = 0; i < 0x1000000; i += 7919)
        {
            var color = new Rgb((byte)(i >> 16), (byte)(i >> 8), (byte)i);
            var (h, s, v) = color.ToHsv();
            Assert.Equal(color, Rgb.FromHsv(h, s, v));
        }
        Assert.Equal(Rgb.Parse("#FF0000"), Rgb.FromHsv(360, 1, 1));
    }
}
