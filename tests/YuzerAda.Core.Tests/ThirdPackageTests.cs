using System.Buffers.Binary;
using System.Net;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Clocks;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Hotkeys;
using YuzerAda.Core.Island;
using YuzerAda.Core.Markets;
using YuzerAda.Core.Net;
using YuzerAda.Core.Processes;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Tools;

namespace YuzerAda.Core.Tests;

public class ProcessTableTests
{
    private const long Base = 0x7000_0000;

    /// <summary>Windows'un yazdığı gibi: kayıt, ardından adı; sıradaki kaydın uzaklığı baştadır.</summary>
    private static byte[] Table(params (long Id, string Name, long Cpu, long Memory)[] rows)
    {
        var buffer = new byte[rows.Length * 256];
        for (var i = 0; i < rows.Length; i++)
        {
            var e = buffer.AsSpan(i * 256, 256);
            var name = Encoding.Unicode.GetBytes(rows[i].Name);
            BinaryPrimitives.WriteUInt32LittleEndian(e, i == rows.Length - 1 ? 0u : 256u);
            BinaryPrimitives.WriteInt64LittleEndian(e[0x08..], rows[i].Memory);
            BinaryPrimitives.WriteInt64LittleEndian(e[0x20..], 1000 + rows[i].Id);
            BinaryPrimitives.WriteInt64LittleEndian(e[0x28..], rows[i].Cpu);
            BinaryPrimitives.WriteUInt16LittleEndian(e[0x38..], (ushort)name.Length);
            BinaryPrimitives.WriteInt64LittleEndian(e[0x40..], name.Length == 0 ? 0 : Base + i * 256 + 0x70);
            BinaryPrimitives.WriteInt64LittleEndian(e[0x50..], rows[i].Id);
            name.CopyTo(e[0x70..]);
        }
        return buffer;
    }

    [Fact]
    public void Parse_ReadsNamesTimesAndMemory_SkippingIdle()
    {
        var table = ProcessTable.Parse(Table((0, "", 5, 0), (4, "System", 10, 100), (812, "Notepad.EXE", 20_000_000, 2048)), Base);
        Assert.Equal([new(4, "System", 1004, TimeSpan.FromTicks(10), 100), new(812, "Notepad", 1812, TimeSpan.FromSeconds(2), 2048)], table);
    }

    [Fact]
    public void Parse_SurvivesBrokenTables()
    {
        Assert.Empty(ProcessTable.Parse([], Base));
        Assert.Empty(ProcessTable.Parse(new byte[40], Base));
        var bad = Table((9, "a.exe", 0, 0));
        BinaryPrimitives.WriteInt64LittleEndian(bad.AsSpan(0x40), 12); // Alanın dışını gösteren ad.
        Assert.Equal("Süreç 9", Assert.Single(ProcessTable.Parse(bad, Base)).Name);
        BinaryPrimitives.WriteUInt32LittleEndian(bad, uint.MaxValue);
        Assert.Single(ProcessTable.Parse(bad, Base));
    }

    private static ProcessSample P(int id, string name, double cpu, long memory, long started = 1) => new(id, name, started, TimeSpan.FromSeconds(cpu), memory);

    [Fact]
    public void Group_SumsTheProgram_AndMeasuresCpuAgainstTheWholeMachine()
    {
        var groups = ProcessTable.Group([P(1, "chrome", 10, 0), P(2, "chrome", 5, 0), P(3, "eski", 9, 0)],
            [P(1, "chrome", 12, 100), P(2, "Chrome", 6, 50), P(3, "yeni", 50, 7, started: 2)], TimeSpan.FromSeconds(2), 4);
        Assert.Equal(2, groups.Count);
        Assert.Equal(("chrome", 0.375, 150L, 2), (groups[0].Name, groups[0].Cpu, groups[0].Memory, groups[0].Members.Count));
        Assert.Equal(("yeni", 0.0), (groups[1].Name, groups[1].Cpu)); // Aynı numarayı alan yeni süreç eskisinin süresiyle ölçülmez.
        Assert.All(ProcessTable.Group([], [P(1, "a", 5, 1)], TimeSpan.Zero, 4), g => Assert.Equal(0, g.Cpu));
    }

    [Fact]
    public void Top_SortsByTheChosenValue()
    {
        ProcessGroup[] all = [new("a", 0.1, 10, []), new("b", 0.5, 5, []), new("c", 0.1, 90, [])];
        Assert.Equal(["b", "c"], ProcessTable.Top(all, false, 2).Select(g => g.Name));
        Assert.Equal(["c", "a", "b"], ProcessTable.Top(all, true, 5).Select(g => g.Name));
    }

    [Theory]
    [InlineData("csrss", false)]
    [InlineData("SVCHOST", false)]
    [InlineData("explorer", false)]
    [InlineData("YuzerAda", false)]
    [InlineData("chrome", true)]
    public void SystemProcesses_CannotBeEnded(string name, bool can) => Assert.Equal(can, ProcessTable.CanEnd(name));

    [Fact]
    public void Texts_AreTurkish()
    {
        Assert.Equal("340 MB", ProcessTable.MemoryText(340L << 20));
        Assert.Equal("1,5 GB", ProcessTable.MemoryText(1536L << 20));
        Assert.Equal("%12,5", ProcessTable.CpuText(0.125));
    }
}

public class PasswordTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void Create_HasEveryChosenKind_AndNothingElse(bool upper, bool digits, bool symbols)
    {
        var o = new PasswordOptions { Length = 6, Upper = upper, Digits = digits, Symbols = symbols };
        for (var i = 0; i < 200; i++)
        {
            var p = PasswordMaker.Create(o);
            Assert.Equal(6, p.Length);
            Assert.Contains(p, char.IsAsciiLetterLower);
            Assert.Equal(upper, p.Any(char.IsAsciiLetterUpper));
            Assert.Equal(digits, p.Any(char.IsAsciiDigit));
            Assert.Equal(symbols, p.Any(c => !char.IsAsciiLetterOrDigit(c)));
            Assert.DoesNotContain(p, c => "lI1O0o'\"\\&<>; ".Contains(c));
        }
    }

    [Fact]
    public void Create_DoesNotRepeat_AndKindsMove()
    {
        var all = Enumerable.Range(0, 500).Select(_ => PasswordMaker.Create(new())).ToList();
        Assert.Equal(500, all.Distinct().Count());
        Assert.True(all.Count(p => char.IsAsciiLetterLower(p[0])) < 450); // İlk karakter hep aynı türden olmasın.
    }

    [Fact]
    public void Strength_GrowsWithLength()
    {
        Assert.Equal("zayıf", PasswordMaker.Strength(new() { Length = 8, Upper = false, Digits = false, Symbols = false }));
        Assert.Equal("güçlü", PasswordMaker.Strength(new()));
        Assert.Equal("çok güçlü", PasswordMaker.Strength(new() { Length = 24 }));
    }
}

public class SnippetTests
{
    private readonly List<Snippet> _list = [];

    [Fact]
    public void Save_AddsEditsAndRenames()
    {
        Assert.True(Snippets.TrySave(_list, " İmza  metni ", " Saygılar\nBT ", null, out _));
        Assert.Equal(("İmza metni", "Saygılar\nBT"), (_list[0].Name, _list[0].Text));
        Assert.True(Snippets.TrySave(_list, "İmza metni", "Yeni", "İmza metni", out _));
        Assert.Equal("Yeni", Assert.Single(_list).Text);
        Assert.True(Snippets.TrySave(_list, "Kapanış", "Yeni", "İmza metni", out _));
        Assert.Equal("Kapanış", Assert.Single(_list).Name);
    }

    [Fact]
    public void Save_RefusesEmptyTooLongAndTakenNames()
    {
        Assert.False(Snippets.TrySave(_list, "a", "  ", null, out var error));
        Assert.Equal("Metni yaz.", error);
        Assert.False(Snippets.TrySave(_list, "a", new string('x', Snippets.MaxText + 1), null, out _));
        Snippets.TrySave(_list, "a", "1", null, out _);
        Snippets.TrySave(_list, "b", "2", null, out _);
        Assert.False(Snippets.TrySave(_list, "a", "2", "b", out _));
        Assert.False(Snippets.TrySave(_list, "A", "yeni", null, out error)); // Yeni metin eskisini ezmez.
        Assert.Equal("Bu adda başka bir metin var.", error);
        Assert.Equal("1", _list[0].Text);
    }

    [Fact]
    public void EmptyName_BecomesTheFirstLine()
    {
        Snippets.TrySave(_list, "", "Merhaba,\ndevamı", null, out _);
        Assert.Equal("Merhaba,", _list[0].Name);
        // Aynı selamla başlayan ikinci metin birincinin yerine geçmez.
        Assert.True(Snippets.TrySave(_list, "", "Merhaba,\nbaşka", null, out _));
        Assert.True(Snippets.TrySave(_list, " ", "Merhaba,\nüçüncü", null, out _));
        Assert.Equal(["Merhaba,", "Merhaba, (2)", "Merhaba, (3)"], _list.Select(s => s.Name));
        Assert.True(Snippets.TrySave(_list, "", "Merhaba,\ndüzenlendi", "Merhaba,", out _));
        Assert.Equal(("Merhaba,", "Merhaba,\ndüzenlendi", 3), (_list[0].Name, _list[0].Text, _list.Count));
    }

    [Fact]
    public void Expand_WritesDateAndTime() =>
        Assert.Equal("28.12.2026 09:05 {başka}", Snippets.Expand("{tarih} {SAAT} {başka}", new DateTime(2026, 12, 28, 9, 5, 0)));

    [Fact]
    public void Palette_FindsSnippetsAndDevices_AndForgetsRemovedOnes()
    {
        var s = new AppSettings();
        s.Tools.Snippets.Add(new() { Name = "İmza", Text = "Saygılarımla" });
        s.Tools.WakeDevices.Add(new() { Name = "NAS", Mac = "00:11:22:33:44:55" });
        s.Tools.Hotkeys["text:İmza"] = "Ctrl+Alt+F9";
        PaletteCatalog.Prune(s);
        Assert.Single(s.Tools.Hotkeys);
        Assert.Equal("text:İmza", PaletteSearch.Find(PaletteCatalog.Build(s), "saygilar", [], 5)[0].Id);
        Assert.Equal("wake:00:11:22:33:44:55", PaletteSearch.Find(PaletteCatalog.Build(s), "nas", [], 5)[0].Id);
        s.Tools.Snippets.Clear();
        PaletteCatalog.Prune(s);
        Assert.Empty(s.Tools.Hotkeys);
    }
}

public class SubnetTests
{
    [Theory]
    [InlineData("192.168.1.10/24", "192.168.1.0", "192.168.1.255", 254)]
    [InlineData("192.168.1.10", "192.168.1.0", "192.168.1.255", 254)]
    [InlineData(" 10.1.2.3 255.255.252.0 ", "10.1.0.0", "10.1.3.255", 1022)]
    [InlineData("10.0.0.5/31", "10.0.0.4", "10.0.0.5", 2)]
    [InlineData("10.0.0.5 / 32", "10.0.0.5", "10.0.0.5", 1)]
    [InlineData("1.2.3.4/0", "0.0.0.0", "255.255.255.255", 4294967294)]
    public void Parse_Computes(string text, string network, string broadcast, long hosts)
    {
        var s = Subnet.Parse(text)!;
        Assert.Equal((network, broadcast, hosts), (Subnet.Text(s.Network), Subnet.Text(s.Broadcast), s.Hosts));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("10.1")]
    [InlineData("10.0.0.256/24")]
    [InlineData("010.0.0.1")]
    [InlineData("10.0.0.1/33")]
    [InlineData("10.0.0.1/-1")]
    [InlineData("10.0.0.1 255.0.255.0")]
    [InlineData("10.0.0.1/24/2")]
    [InlineData("fe80::1/64")]
    public void Parse_RefusesOthers(string? text) => Assert.Null(Subnet.Parse(text));

    [Fact]
    public void Describe_ListsTheRange()
    {
        var text = Subnet.Parse("172.20.5.9/20")!.Describe();
        Assert.Contains("172.20.0.0/20", text);
        Assert.Contains("255.255.240.0", text);
        Assert.Contains("0.0.15.255", text);
        Assert.Contains("172.20.0.1 – 172.20.15.254", text);
        Assert.Contains("4.094", text);
        Assert.Contains("özel ağ", text);
        Assert.Contains("Yayın:     yok", Subnet.Parse("8.8.8.8/32")!.Describe());
        Assert.Contains("genel internet", Subnet.Parse("8.8.8.8/32")!.Describe());
    }
}

public class WakeTests
{
    [Theory]
    [InlineData("aa-bb-cc-dd-ee-0f", "AA:BB:CC:DD:EE:0F")]
    [InlineData("AABB.CCDD.EE0F", "AA:BB:CC:DD:EE:0F")]
    [InlineData("aabbccddee0f", "AA:BB:CC:DD:EE:0F")]
    [InlineData("AA:BB:CC:DD:EE", null)]
    [InlineData("AA:BB:CC:DD:EE:GG", null)]
    [InlineData("FF:FF:FF:FF:FF:FF", null)]
    [InlineData("00:00:00:00:00:00", null)]
    [InlineData("", null)]
    public void Mac_IsNormalized(string text, string? expected) => Assert.Equal(expected, WakeOnLan.Mac(text));

    [Fact]
    public void Packet_IsSixFfAndSixteenAddresses()
    {
        var p = WakeOnLan.Packet("00:11:22:33:44:55");
        Assert.Equal(102, p.Length);
        Assert.All(p[..6], b => Assert.Equal(0xFF, b));
        for (var i = 0; i < 16; i++) Assert.Equal([0x00, 0x11, 0x22, 0x33, 0x44, 0x55], p[(6 + i * 6)..(12 + i * 6)]);
    }

    [Fact]
    public void Read_TakesNameWithMacOrIp()
    {
        Assert.Equal(("NAS", "00:11:22:33:44:55", null), WakeOnLan.Read("NAS = 00-11-22-33-44-55"));
        Assert.Equal(("00:11:22:33:44:55", "00:11:22:33:44:55", null), WakeOnLan.Read("001122334455"));
        Assert.Equal(("Muhasebe", null, "192.168.1.20"), WakeOnLan.Read("Muhasebe=192.168.1.20"));
        Assert.Null(WakeOnLan.Read("NAS = sunucu"));
        Assert.Null(WakeOnLan.Read(" "));
    }

    [Fact]
    public void Add_RefusesTheSameDevice()
    {
        List<WakeDevice> list = [];
        Assert.True(WakeOnLan.TryAdd(list, "a", "00:11:22:33:44:55", out _));
        Assert.False(WakeOnLan.TryAdd(list, "b", "00:11:22:33:44:55", out _));
        Assert.Single(list);
    }
}

public class RatesTests
{
    private static string Xml(string date, string usd) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <?xml-stylesheet type="text/xsl" href="isokur.xsl"?>
        <Tarih_Date Tarih="{date}" Date="x" Bulten_No="2026/244">
          <Currency CrossOrder="0" Kod="USD" CurrencyCode="USD"><Unit>1</Unit><ForexBuying>51</ForexBuying><ForexSelling>{usd}</ForexSelling></Currency>
          <Currency CrossOrder="1" Kod="JPY" CurrencyCode="JPY"><Unit>100</Unit><ForexSelling>32.0000</ForexSelling></Currency>
          <Currency CrossOrder="2" Kod="XDR" CurrencyCode="XDR"><Unit>1</Unit><ForexSelling/></Currency>
        </Tarih_Date>
        """;

    private sealed class Stub : HttpMessageHandler
    {
        public Dictionary<string, string> Pages { get; } = [];
        public List<string> Asked { get; } = [];
        public HashSet<string> Broken { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Asked.Add(url);
            if (Broken.Contains(url)) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            return Task.FromResult(Pages.TryGetValue(url, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) } : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private const string Today = "https://www.tcmb.gov.tr/kurlar/today.xml";
    private const string Gold = "https://api.gold-api.com/price/XAU";
    private readonly Stub _web = new();
    private readonly RatesClient _client;

    private readonly FakeTimeProvider _time = new();

    public RatesTests() => _client = new RatesClient(new HttpClient(_web), _time);

    [Fact]
    public async Task Refresh_ReadsPricesChangeAndGold()
    {
        // 28 Aralık pazartesi: önceki liste cuma günündedir.
        _web.Pages[Today] = Xml("28.12.2026", "51.0000");
        _web.Pages["https://www.tcmb.gov.tr/kurlar/202612/25122026.xml"] = Xml("25.12.2026", "50.0000");
        _web.Pages[Gold] = """{"price":3110.34768,"symbol":"XAU"}""";
        Assert.True(await _client.RefreshAsync(true));
        Assert.Equal(
            [
                new("USD", "ABD doları", "51,0000 ₺", 0.02m), new("JPY", "Japon yeni", "0,3200 ₺", 0m), new("GRAM", "Gram altın", "5.100,00 ₺", null),
                new("ONS", "Ons altın", "3.110,35 $", null), new("EUR", "Euro", "–", null),
            ],
            _client.Last!.Quotes(["USD", "JPY", "GRAM", "ONS", "EUR", "yok"]));

        // Aynı liste sürerken önceki gün yeniden aranmaz.
        _web.Asked.Clear();
        Assert.True(await _client.RefreshAsync(false));
        Assert.Equal([Today], _web.Asked);
    }

    [Fact]
    public async Task BrokenPreviousDay_IsRetried_NotTakenForAHoliday()
    {
        const string friday = "https://www.tcmb.gov.tr/kurlar/202612/25122026.xml";
        _web.Pages[Today] = Xml("28.12.2026", "51.0000");
        _web.Pages[friday] = Xml("25.12.2026", "50.0000");
        _web.Pages["https://www.tcmb.gov.tr/kurlar/202612/24122026.xml"] = Xml("24.12.2026", "40.0000");
        _web.Broken.Add(friday);
        await _client.RefreshAsync(false);
        Assert.Null(_client.Last!.Quotes(["USD"])[0].Change);
        _web.Broken.Clear();
        await _client.RefreshAsync(false);
        Assert.Equal(0.02m, _client.Last!.Quotes(["USD"])[0].Change);
    }

    [Fact]
    public async Task GoldTime_IsWhenGoldWasRead()
    {
        _web.Pages[Today] = Xml("28.12.2026", "51.0000");
        _web.Pages[Gold] = """{"price":3000}""";
        await _client.RefreshAsync(true);
        var read = _time.GetUtcNow();
        _time.Advance(TimeSpan.FromHours(5));
        _web.Broken.Add(Gold);
        await _client.RefreshAsync(true);
        Assert.Equal((3000m, read), (_client.Last!.OunceUsd!.Value, _client.Last.OunceAt));
        _web.Broken.Clear();
        _web.Broken.Add(Today);
        await _client.RefreshAsync(true);
        Assert.Equal(_time.GetUtcNow(), _client.Last!.OunceAt);
    }

    [Fact]
    public async Task Failure_KeepsTheLastPrices()
    {
        Assert.False(await _client.RefreshAsync(true));
        Assert.Null(_client.Last);
        _web.Pages[Today] = Xml("28.12.2026", "51.0000");
        Assert.False(await _client.RefreshAsync(true)); // Altın okunamadı.
        Assert.Equal("–", _client.Last!.Quotes(["GRAM"])[0].Price);
        _web.Pages[Gold] = """{"price":"yok"}""";
        _web.Pages[Today] = "<html>bakım</html>";
        Assert.False(await _client.RefreshAsync(true));
        Assert.Equal("51,0000 ₺", _client.Last!.Quotes(["USD"])[0].Price);
        _web.Pages[Today] = "bozuk";
        Assert.False(await _client.RefreshAsync(false));
    }
}

public class WorldClockTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    private static CityTime At(string city, string utc) => WorldClock.At(WorldClock.Find(city)!, DateTimeOffset.Parse(utc + "Z", System.Globalization.CultureInfo.InvariantCulture), Istanbul)!;

    [Fact]
    public void EveryCity_HasAKnownZone_AndAUniqueName()
    {
        Assert.All(WorldClock.All, c => Assert.True(TimeZoneInfo.TryFindSystemTimeZoneById(c.Zone, out _), c.Zone));
        Assert.Equal(WorldClock.All.Count, WorldClock.All.Select(c => c.Name).Distinct().Count());
        Assert.All(WorldClock.Defaults, c => Assert.NotNull(WorldClock.Find(c)));
    }

    [Fact]
    public void At_ShowsDifferenceAndDay()
    {
        Assert.Equal(new("Londra", "09:00", "−3 sa", true), At("Londra", "2026-12-28T09:00:00"));
        Assert.Equal(new("Londra", "10:00", "−2 sa", true), At("Londra", "2026-07-28T09:00:00")); // Yaz saati.
        Assert.Equal(new("Tokyo", "03:00", "+6 sa · yarın", false), At("Tokyo", "2026-12-28T18:00:00"));
        Assert.Equal(new("Los Angeles", "14:00", "−11 sa · dün", true), At("Los Angeles", "2026-12-28T22:00:00"));
        Assert.Equal("+2 sa 30 dk", At("Delhi", "2026-12-28T09:00:00").Note);
        Assert.Equal("+30 dk", At("Tahran", "2026-12-28T09:00:00").Note);
        Assert.Equal("aynı saat", At("Moskova", "2026-12-28T09:00:00").Note);
    }
}

public class FocusTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 15, 0, 0); // Çarşamba.

    [Fact]
    public void OnlyFinishedWorkRounds_AreCounted()
    {
        var time = new FakeTimeProvider();
        var timer = new CountdownTimer(time);
        var pomodoro = new Pomodoro(timer);
        List<TimeSpan> done = [];
        pomodoro.WorkFinished += done.Add;
        void Finish()
        {
            time.Advance(timer.Remaining);
            Assert.True(timer.TryConsumeFinished() && pomodoro.Advance());
        }

        pomodoro.Start(TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));
        Finish();
        Finish(); // Mola sayılmaz.
        pomodoro.Skip(); // Atlanan tur sayılmaz.
        Assert.Equal(PomodoroPhase.Break, pomodoro.Phase);
        pomodoro.Stop();
        Assert.False(pomodoro.Advance());
        Assert.Equal([TimeSpan.FromMinutes(25)], done);
    }

    [Fact]
    public void Log_CountsTodayAndTheWeekFromMonday()
    {
        Dictionary<string, FocusDay> log = [];
        FocusLog.Record(log, Now.AddDays(-500), TimeSpan.FromMinutes(25));
        FocusLog.Record(log, Now.AddDays(-3), TimeSpan.FromMinutes(25)); // Geçen pazar.
        FocusLog.Record(log, Now.AddDays(-2), TimeSpan.FromMinutes(50));
        FocusLog.Record(log, Now, TimeSpan.FromMinutes(25));
        FocusLog.Record(log, Now, TimeSpan.FromMinutes(25));
        Assert.Equal(3, log.Count); // Çok eski gün silinir.
        var week = FocusLog.Week(log, Now);
        Assert.Equal((7, DayOfWeek.Monday, 3, 100), (week.Count, week[0].Date.DayOfWeek, week.Sum(d => d.Day.Rounds), week.Sum(d => d.Day.Minutes)));
        Assert.Equal("Bugün 2 tur · 50 dk", FocusLog.Text("Bugün", FocusLog.On(log, Now).Rounds, FocusLog.On(log, Now).Minutes));
        Assert.Equal("Bu hafta 3 tur · 1 sa 40 dk", FocusLog.Text("Bu hafta", 3, 100));
        Assert.Equal("Bugün henüz tur yok", FocusLog.Text("Bugün", 0, 0));
        Assert.Equal(DayOfWeek.Monday, FocusLog.Week(log, new DateTime(2027, 1, 3))[0].Date.DayOfWeek);
    }
}

public class PaletteHotkeyFallbackTests
{
    private static readonly (string, string)[] Known = [("palette", "Ctrl+Alt+Space"), ("tab:home", "")];

    [Fact]
    public void Alternatives_AreValidAndWithoutWarnings() => Assert.All(AppActions.PaletteAlternatives, text =>
    {
        Assert.True(HotkeyGesture.TryParse(text, out var g) && g.IsValid, text);
        Assert.Null(g.Warning);
    });

    [Fact]
    public void FirstFree_SkipsWhatIsTaken()
    {
        var stored = new Dictionary<string, string> { ["tab:home"] = AppActions.PaletteAlternatives[0] };
        Assert.Equal(AppActions.PaletteAlternatives[1], HotkeyMap.FirstFree(stored, Known, "palette", AppActions.PaletteAlternatives, _ => true)?.ToString());
        Assert.Equal(AppActions.PaletteAlternatives[2],
            HotkeyMap.FirstFree(stored, Known, "palette", AppActions.PaletteAlternatives, g => g.ToString() != AppActions.PaletteAlternatives[1])?.ToString());
        Assert.Null(HotkeyMap.FirstFree(stored, Known, "palette", AppActions.PaletteAlternatives, _ => false));
    }
}

public class ThirdPackageSettingsTests
{
    [Fact]
    public void Normalize_CleansWhatWasEditedByHand()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, """
                {"Cities":["Tokyo","Yok","Tokyo",null],"Currencies":null,"Focus":{"2026-12-28":{"Rounds":2,"Minutes":50},"dün":{"Rounds":1},"2026-12-27":null},
                 "Tools":{"Snippets":[{"Name":"a","Text":"1"},{"Name":"A","Text":"2"},{"Name":"b"},null],"WakeDevices":[{"Name":"","Mac":"aabbccddee0f"},{"Name":"x","Mac":"?"}],"Password":{"Length":900}}}
                """);
            var s = new SettingsStore(path).Load();
            Assert.Equal(["Tokyo"], s.Cities);
            Assert.Equal(Currencies.Defaults, s.Currencies);
            Assert.Equal("2026-12-28", Assert.Single(s.Focus).Key);
            Assert.Equal("1", Assert.Single(s.Tools.Snippets).Text);
            Assert.Equal(("AA:BB:CC:DD:EE:0F", "AA:BB:CC:DD:EE:0F"), (Assert.Single(s.Tools.WakeDevices).Name, s.Tools.WakeDevices[0].Mac));
            Assert.Equal(PasswordOptions.MaxLength, s.Tools.Password.Length);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EmptyLists_StayEmpty()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, """{"Cities":[],"Currencies":[]}""");
            var s = new SettingsStore(path).Load();
            Assert.Empty(s.Cities);
            Assert.Empty(s.Currencies);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
