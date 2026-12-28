using YuzerAda.Core.Expiry;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class ExpiryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.FromHours(3));

    [Theory]
    [InlineData("site.com", "site.com")]
    [InlineData("www.posta.site.com", "site.com")]
    [InlineData("Panel.Sirket.com.tr", "sirket.com.tr")]
    [InlineData("okul.k12.tr", "okul.k12.tr")]
    [InlineData("belediye.bel.tr", "belediye.bel.tr")]
    [InlineData("sirket.tr", "sirket.tr")]
    [InlineData("a.sirket.co.uk", "sirket.co.uk")]
    [InlineData("site.com.", "site.com")]
    [InlineData("çiçek.com.tr", "xn--iek-1lab.com.tr")]
    public void Registrable_FindsTheRegisteredName(string host, string expected) => Assert.Equal(expected, Domains.Registrable(host));

    [Theory]
    [InlineData("sunucu")]
    [InlineData("10.0.0.5")]
    [InlineData("::1")]
    [InlineData("dc01.sirket.local")]
    [InlineData("nas.lan")]
    [InlineData("nas.home.arpa")]
    [InlineData("pc.internal")]
    [InlineData("com.tr")]
    public void Registrable_IsNullForPrivateNames(string host) => Assert.Null(Domains.Registrable(host));

    [Fact]
    public void Rdap_ReadsExpirationEvent()
    {
        const string json = """{"events":[{"eventAction":"registration","eventDate":"1995-08-14T04:00:00Z"},{"eventAction":"expiration","eventDate":"2027-08-13T04:00:00Z"}]}""";
        Assert.Equal(new DateTimeOffset(2027, 8, 13, 4, 0, 0, TimeSpan.Zero), DomainRecords.RdapExpiry(json));
    }

    [Theory]
    [InlineData("""{"events":[]}""")]
    [InlineData("""{}""")]
    [InlineData("[]")]
    [InlineData("<html>")]
    [InlineData("""{"events":[{"eventAction":"expiration","eventDate":"yarın"}]}""")]
    [InlineData("""{"events":"x"}""")]
    [InlineData("""{"events":[5,{"eventAction":3}]}""")]
    public void Rdap_WithoutADate_IsNull(string json) => Assert.Null(DomainRecords.RdapExpiry(json));

    [Fact]
    public void RdapServer_IsFoundByTopLevelDomain()
    {
        const string json = """{"services":[[["net","com"],["http://eski/","https://rdap.verisign.com/com/v1/"]],[["org"],["https://rdap.org.example"]]]}""";
        Assert.Equal("https://rdap.verisign.com/com/v1/domain/site.com", DomainRecords.RdapUrl(json, "site.com")?.AbsoluteUri);
        Assert.Equal("https://rdap.org.example/domain/site.org", DomainRecords.RdapUrl(json, "site.org")?.AbsoluteUri);
        Assert.Null(DomainRecords.RdapUrl(json, "site.com.tr"));
        Assert.Null(DomainRecords.RdapUrl("bozuk", "site.com"));
    }

    [Theory]
    [InlineData("Created on..............: 1996-Oct-01.\nExpires on..............: 2027-Sep-30.", "2027-09-30")] // .tr
    [InlineData("   Registry Expiry Date: 2027-08-13T04:00:00Z\r\n", "2027-08-13")]
    [InlineData("Registrar Registration Expiration Date: 2027-08-13T04:00:00Z", "2027-08-13")]
    [InlineData("        Expiry date:  05-Mar-2027", "2027-03-05")]   // .uk
    [InlineData("paid-till:     2027-03-05T21:00:00Z", "2027-03-05")]
    [InlineData("expires:       2027-03-05", "2027-03-05")]
    [InlineData("Expiration Date: 2027/03/05 10:00:00", "2027-03-05")]
    [InlineData("expires............: 5.3.2027 10:12:13", "2027-03-05")] // .fi: gün önce yazılır
    public void Whois_ReadsExpiry(string text, string expected) =>
        Assert.Equal(expected, DomainRecords.WhoisExpiry(text)?.ToString("yyyy-MM-dd"));

    [Fact]
    public void Whois_WithoutATime_LastsUntilTheEveningOfThatDay()
    {
        var at = DomainRecords.WhoisExpiry("Expires on..............: 2027-Sep-30.")!.Value;
        var morning = new DateTimeOffset(at.Date.AddHours(9), at.Offset);
        Assert.Equal(0, ExpiryRules.Threshold(at, morning));
        Assert.Equal(-1, ExpiryRules.Threshold(at, morning.AddDays(1)));
    }

    [Theory]
    [InlineData("Registry Expiry Date: 2027-08-13T04:05:00Z", "2027-08-13T04:05:00Z")]
    [InlineData("paid-till: 2027-03-05T21:00:00+03:00", "2027-03-05T18:00:00Z")]
    [InlineData("Expiration Date: 2027/03/05 10:00:00", "2027-03-05T10:00:00Z")]
    [InlineData("Expiry date: 2027-03-05 10:00:00 UTC", "2027-03-05T10:00:00Z")]
    public void Whois_ReadsTheTime(string text, string expected) => Assert.Equal(DateTimeOffset.Parse(expected), DomainRecords.WhoisExpiry(text));

    [Theory]
    [InlineData("")]
    [InlineData("No match found for \"yok.com.tr\"")]
    [InlineData("% The expiry date is not published: see website")]
    public void Whois_WithoutADate_IsNull(string text) => Assert.Null(DomainRecords.WhoisExpiry(text));

    [Fact]
    public void WhoisServer_IsReadFromIana()
    {
        Assert.Equal("whois.trabis.gov.tr", DomainRecords.WhoisServer("% IANA\ndomain:       TR\nwhois:        whois.trabis.gov.tr\n\nstatus: ACTIVE"));
        Assert.Null(DomainRecords.WhoisServer("domain: XX\nwhois:\nstatus: ACTIVE"));
        Assert.Null(DomainRecords.WhoisServer("whois: kötü sunucu/;calc"));
    }

    [Theory]
    [InlineData("site.com", "site.com", 443)]
    [InlineData("https://site.com/giris", "site.com", 443)]
    [InlineData("posta.site.com:993", "posta.site.com", 993)]
    [InlineData("10.0.0.5:8443", "10.0.0.5", 8443)]
    public void Add_AcceptsHostPortAndUrl(string input, string host, int port)
    {
        List<string> list = [];
        Assert.True(ExpiryTargets.TryAdd(list, input, out _));
        Assert.Equal(new ExpiryTarget(host, port, IsAdded: true), Assert.Single(ExpiryTargets.Build(new ToolSettings { Expiries = list })));
    }

    [Theory]
    [InlineData("http://site.com", "Sertifika https adreslerinde olur; başında https:// ile ya da yalnızca adıyla yazın.")]
    [InlineData("bu olmaz", "Adres anlaşılamadı. Örnek: site.com, posta.site.com:993")]
    [InlineData("SITE.com:443", "Bu adres zaten izleniyor.")]
    public void Add_Rejects(string input, string error)
    {
        List<string> list = ["site.com"];
        Assert.False(ExpiryTargets.TryAdd(list, input, out var why));
        Assert.Equal(error, why);
        Assert.Single(list);
    }

    [Fact]
    public void MonitoredHttpsSites_AreIncluded_ButNotLookedUpAtRegistries()
    {
        var tools = new ToolSettings
        {
            Expiries = ["site.com"],
            Monitors = [new() { Address = "https://SITE.com/a" }, new() { Address = "https://panel.sirket.com.tr:8443/" }, new() { Address = "http://x.com" }, new() { Address = "sunucu" }],
        };
        Assert.Equal([new ExpiryTarget("site.com", 443, true), new ExpiryTarget("panel.sirket.com.tr", 8443, false)], ExpiryTargets.Build(tools));
        Assert.Equal("site.com", ExpiryTargets.Build(tools)[0].Domain);
        Assert.Null(ExpiryTargets.Build(tools)[1].Domain);
    }

    [Theory]
    [InlineData(31, null)]
    [InlineData(30, 30)]
    [InlineData(20, 30)]
    [InlineData(14, 14)]
    [InlineData(5, 7)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Alert_AtEachThreshold(int days, int? threshold) => Assert.Equal(threshold, ExpiryRules.Threshold(Now.AddDays(days).AddMinutes(1), Now));

    [Fact]
    public void Expired_IsItsOwnThreshold() => Assert.Equal(-1, ExpiryRules.Threshold(Now.AddMinutes(-1), Now));

    [Fact]
    public void Alerts_OncePerThreshold_AndAgainAfterRenewal()
    {
        Dictionary<string, int> told = [];
        var cert = new ExpiryDate(ExpiryKind.Certificate, "site.com", Now.AddDays(20));
        Assert.Equal(("site.com sertifikası 20 gün sonra bitiyor", "17 Ocak 2027"), ExpiryRules.Announce([cert], told, Now).Single());
        Assert.Empty(ExpiryRules.Announce([cert], told, Now));
        Assert.Empty(ExpiryRules.Announce([cert], told, Now.AddDays(5)));
        Assert.Single(ExpiryRules.Announce([cert], told, Now.AddDays(6)));
        var renewed = cert with { At = Now.AddDays(380) };
        Assert.Empty(ExpiryRules.Announce([renewed], told, Now.AddDays(7)));
        Assert.Empty(told); // Yenilenen sertifikanın kaydı kalmaz.
        Assert.Single(ExpiryRules.Announce([renewed], told, Now.AddDays(360)));
    }

    [Fact]
    public void Alerts_KeepRecordsOfHostsThatDidNotAnswer()
    {
        Dictionary<string, int> told = new() { ["Certificate|baska.com|2027-01-10"] = 14 };
        ExpiryRules.Announce([new(ExpiryKind.Certificate, "site.com", Now.AddDays(200))], told, Now);
        Assert.Single(told);
    }

    [Fact]
    public void Alerts_AreGroupedWhenMany()
    {
        ExpiryDate[] dates = [new(ExpiryKind.Certificate, "a.com", Now.AddDays(3)), new(ExpiryKind.Domain, "b.com", Now.AddDays(-2)), new(ExpiryKind.Certificate, "c.com", Now.AddDays(9))];
        Assert.Equal(("3 sürenin bitişi yaklaştı ya da geçti", "b.com alan adı, a.com sertifikası, c.com sertifikası"), ExpiryRules.Announce(dates, [], Now).Single());
    }

    [Theory]
    [InlineData(-3, "3 gün önce bitti")]
    [InlineData(0, "bugün bitiyor")]
    [InlineData(1, "yarın bitiyor")]
    [InlineData(45, "45 gün")]
    public void Left_IsShort(int days, string expected) => Assert.Equal(expected, ExpiryRules.Left(Now.AddDays(days).AddMinutes(days < 0 ? -1 : 1), Now));

    [Fact]
    public void Left_ExpiredToday() => Assert.Equal("bugün bitti", ExpiryRules.Left(Now.AddMinutes(-5), Now));
}

public class ExpiryStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Status_ShowsBothDates()
    {
        var both = new ExpiryResult(Now.AddDays(43), null, Now.AddDays(210), null);
        Assert.Equal("SSL 43 gün · Alan adı 210 gün", ExpiryRules.Status(both, Now));
        Assert.Equal(ExpiryLevel.Good, ExpiryRules.Level(both, Now));
        Assert.Equal("Denetleniyor…", ExpiryRules.Status(null, Now));
        Assert.Equal("SSL bağlanılamadı", ExpiryRules.Status(new(null, "bağlanılamadı", null, null), Now));
    }

    [Theory]
    [InlineData(200, 20, ExpiryLevel.Soon)]
    [InlineData(5, 200, ExpiryLevel.Bad)]
    [InlineData(-1, 200, ExpiryLevel.Bad)]
    public void Level_FollowsTheNearest(int certificate, int domain, ExpiryLevel level) =>
        Assert.Equal(level, ExpiryRules.Level(new(Now.AddDays(certificate), null, Now.AddDays(domain), null), Now));

    [Fact]
    public void Level_IsUnknown_WhenTheCertificateCouldNotBeRead() =>
        Assert.Equal(ExpiryLevel.Unknown, ExpiryRules.Level(new(null, "bağlanılamadı", Now.AddDays(200), null), Now));

    [Fact]
    public void Settings_AreCleaned()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(path, """{"Tools":{"Expiries":["SITE.com","site.com:443","bozuk adres",null],"Services":["Spooler","spooler",""," "],"ExpiryAlerts":null},"Notifications":{"MeetingLead":-5}}""");
        var s = new SettingsStore(path).Load();
        File.Delete(path);
        Assert.Equal(["site.com"], s.Tools.Expiries);
        Assert.Equal(["Spooler"], s.Tools.Services);
        Assert.Empty(s.Tools.ExpiryAlerts);
        Assert.Equal(0, s.Notifications.MeetingLead);
        Assert.Contains(s.Widgets, w => w.Kind == WidgetKind.Agenda);
    }
}
