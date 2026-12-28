using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class MonitoringTests
{
    [Theory]
    [InlineData("sunucu", ProbeKind.Ping, "sunucu", 0)]
    [InlineData("  dc01.sirket.local  ", ProbeKind.Ping, "dc01.sirket.local", 0)]
    [InlineData("192.168.1.1", ProbeKind.Ping, "192.168.1.1", 0)]
    [InlineData("örnek.com", ProbeKind.Ping, "örnek.com", 0)]
    [InlineData("IŞIK-PC", ProbeKind.Ping, "IŞIK-PC", 0)]
    [InlineData("yazici_2.kat", ProbeKind.Ping, "yazici_2.kat", 0)]
    [InlineData("::1", ProbeKind.Ping, "::1", 0)]
    [InlineData("[::1]", ProbeKind.Ping, "::1", 0)]
    [InlineData("fe80::1", ProbeKind.Ping, "fe80::1", 0)]
    [InlineData("fe80::1%12", ProbeKind.Ping, "fe80::1%12", 0)]
    [InlineData("fe80::1%olmayan0", ProbeKind.Ping, "fe80::1%olmayan0", 0)]   // arayüz adı bu makinede aranmaz
    [InlineData("::ffff:10.0.0.1", ProbeKind.Ping, "::ffff:10.0.0.1", 0)]
    [InlineData("sunucu:3389", ProbeKind.Tcp, "sunucu", 3389)]
    [InlineData("10.0.0.5:1", ProbeKind.Tcp, "10.0.0.5", 1)]
    [InlineData("örnek.com:65535", ProbeKind.Tcp, "örnek.com", 65535)]
    [InlineData("[::1]:443", ProbeKind.Tcp, "::1", 443)]
    [InlineData("[2001:db8::10]:22", ProbeKind.Tcp, "2001:db8::10", 22)]
    [InlineData("255.255.255.255", ProbeKind.Ping, "255.255.255.255", 0)]
    [InlineData("0.0.0.0", ProbeKind.Ping, "0.0.0.0", 0)]
    [InlineData("3com.yerel", ProbeKind.Ping, "3com.yerel", 0)]
    [InlineData("sube-2.sirket.com:0080", ProbeKind.Tcp, "sube-2.sirket.com", 80)]
    [InlineData("\t sunucu:3389\r\n", ProbeKind.Tcp, "sunucu", 3389)]   // panodan satır sonuyla gelir
    [InlineData("\u00a0sunucu\u00a0", ProbeKind.Ping, "sunucu", 0)]
    [InlineData("İSTANBUL", ProbeKind.Ping, "İSTANBUL", 0)]
    [InlineData("ıspanak.yerel", ProbeKind.Ping, "ıspanak.yerel", 0)]
    [InlineData("çğıöşü-ÇĞİÖŞÜ:80", ProbeKind.Tcp, "çğıöşü-ÇĞİÖŞÜ", 80)]
    [InlineData("a", ProbeKind.Ping, "a", 0)]
    [InlineData("FE80::A", ProbeKind.Ping, "FE80::A", 0)]
    [InlineData("1:2:3:4:5:6:7:8", ProbeKind.Ping, "1:2:3:4:5:6:7:8", 0)]
    [InlineData("::1:80", ProbeKind.Ping, "::1:80", 0)]   // ayraçsız IPv6'da son parça port değildir
    [InlineData("[::1]:1", ProbeKind.Tcp, "::1", 1)]
    [InlineData("[::1]:65535", ProbeKind.Tcp, "::1", 65535)]
    [InlineData("[fe80::1%12]:445", ProbeKind.Tcp, "fe80::1%12", 445)]
    [InlineData("sunucu:65535", ProbeKind.Tcp, "sunucu", 65535)]
    [InlineData("sunucu:1", ProbeKind.Tcp, "sunucu", 1)]
    public void TryParse_HostAndPort(string text, ProbeKind kind, string host, int port)
    {
        Assert.True(EndpointParser.TryParse(text, out var endpoint));
        Assert.Equal(new Endpoint(kind, host, port, null), endpoint);
    }

    [Theory]
    [InlineData("http://site.com", "site.com", 80, "http://site.com/")]
    [InlineData("https://site.com", "site.com", 443, "https://site.com/")]
    [InlineData("HTTPS://Portal.Sirket.com:8443/durum?a=b", "Portal.Sirket.com", 8443, "https://portal.sirket.com:8443/durum?a=b")]
    [InlineData("Http://intranet/saglik", "intranet", 80, "http://intranet/saglik")]
    [InlineData("https://örnek.com/yol", "örnek.com", 443, "https://örnek.com/yol")]
    [InlineData("http://192.168.1.10:8080", "192.168.1.10", 8080, "http://192.168.1.10:8080/")]
    [InlineData("http://[::1]:8080/", "::1", 8080, "http://[::1]:8080/")]
    [InlineData("https://x.com/?a=b", "x.com", 443, "https://x.com/?a=b")]
    [InlineData("hTTpS://x.y", "x.y", 443, "https://x.y/")]
    [InlineData("http://[::1]", "::1", 80, "http://[::1]/")]
    [InlineData("http://yazici_2.kat/", "yazici_2.kat", 80, "http://yazici_2.kat/")]
    [InlineData("https://site.com:443", "site.com", 443, "https://site.com/")]
    [InlineData("http://site.com:65535/", "site.com", 65535, "http://site.com:65535/")]
    [InlineData("http://site.com?x=1#bölüm", "site.com", 80, "http://site.com/?x=1#b%C3%B6l%C3%BCm")]
    [InlineData("https://site.com/arama?q=http://diger.com", "site.com", 443, "https://site.com/arama?q=http://diger.com")]
    [InlineData("  https://site.com/yol\r\n", "site.com", 443, "https://site.com/yol")]
    public void TryParse_Http(string text, string host, int port, string url)
    {
        Assert.True(EndpointParser.TryParse(text, out var endpoint));
        Assert.Equal((ProbeKind.Http, host, port, url), (endpoint.Kind, endpoint.Host, endpoint.Port, endpoint.Url?.AbsoluteUri));
        Assert.Equal(port, endpoint.Url!.Port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sunucu 1")]
    [InlineData("sunucu :80")]
    [InlineData(".sunucu")]
    [InlineData("a..b")]
    [InlineData("sunucu:")]
    [InlineData(":80")]
    [InlineData("sunucu:0")]
    [InlineData("sunucu:65536")]
    [InlineData("sunucu:http")]
    [InlineData("sunucu:+80")]
    [InlineData("sunucu:8 0")]
    [InlineData("sunucu:99999999999")]
    [InlineData("sunucu/yol")]
    [InlineData("\\\\sunucu\\paylasim")]
    [InlineData("\"sunucu\"")]
    [InlineData("kullanici@sunucu")]
    [InlineData("a=b")]
    [InlineData("ftp://site.com")]
    [InlineData("file:///c:/dosya.txt")]
    [InlineData("tcp://sunucu:3389")]
    [InlineData("sunucu://")]
    [InlineData("http://")]
    [InlineData("https:///yol")]
    [InlineData("http://:80")]
    [InlineData("http://a b.com")]
    [InlineData("http://site.com/a b")]
    [InlineData("http://site.com:0/")]
    [InlineData("http://site.com:99999")]
    [InlineData("http://site..com")]
    [InlineData("http:/site.com")]
    [InlineData("1:2")]
    [InlineData(":::")]
    [InlineData("2001:db8::g")]
    [InlineData("[::1")]
    [InlineData("::1]")]
    [InlineData("[::1]443")]
    [InlineData("[::1]:")]
    [InlineData("[::1]:0")]
    [InlineData("[sunucu]:80")]
    [InlineData("[10.0.0.1]:80")]
    [InlineData("[]")]
    [InlineData("fe80::1%")]
    // Sayıyla biten ad IPv4 olmak zorundadır; yazım hatası sessizce "bulunamayan sunucu"ya dönüşmesin.
    [InlineData("192.168.1.300")]
    [InlineData("192.168.1")]
    [InlineData("1.2.3.4.5")]
    [InlineData("3389")]
    [InlineData("10.0.0.300:80")]
    [InlineData("http://192.168.1.999/")]
    // Baştaki sıfır Windows'ta sekizlik sayılır: 010.0.0.1 aslında 8.0.0.1'dir.
    [InlineData("010.0.0.1")]
    [InlineData("-sunucu")]
    [InlineData("sunucu-")]
    [InlineData("a.-b.com")]
    [InlineData("http://-site.com")]
    // Adresin içindeki parola ayarlarda ve bildirimlerde açıkta kalırdı.
    [InlineData("https://admin:parola@site.com/")]
    [InlineData("https://admin@site.com/")]
    [InlineData("sunucu\t1")]
    [InlineData("su\nnucu")]
    [InlineData("sunucu\u00a0x")]
    [InlineData("sunucu\u200b")]   // görünmez boşluk
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a.b..")]
    [InlineData(".:80")]
    [InlineData(":")]
    [InlineData("sunucu:80:")]
    [InlineData("sunucu:80/")]
    [InlineData("sunucu:-1")]
    [InlineData("sunucu:0x50")]
    [InlineData("sunucu:1e3")]
    [InlineData("sunucu:٨٠")]
    [InlineData("sunucu:80,5")]
    [InlineData("sunucu:2147483648")]
    [InlineData("sunucu:4294967376")]   // 32 bit taşınca 80 olurdu
    [InlineData("[::1]:65536")]
    [InlineData("[::1]:99999999999")]
    [InlineData("[::1]:80:80")]
    [InlineData("[::1]]")]
    [InlineData("[[::1]]")]
    [InlineData("[")]
    [InlineData("]")]
    [InlineData("1::2::3")]
    [InlineData("1:2:3:4:5:6:7:8:9")]
    [InlineData("12345::1")]
    [InlineData("😀.com")]
    [InlineData("://x")]
    [InlineData("httpx://site.com")]
    [InlineData("ws://site.com")]
    [InlineData("a=http://site.com")]
    [InlineData("http:site.com")]
    [InlineData("http://site.com:")]
    [InlineData("http://site.com:65536")]
    [InlineData("http://site.com:80:80")]
    [InlineData("http://site.com\\yol")]
    [InlineData("http://::1/")]
    [InlineData("http://.")]
    [InlineData("http://?a=b")]
    [InlineData("http://#x")]
    // Denetim karakteri sayı da değildir, adres de: ayarlara görünmeyen bir karakterle yazılırdı.
    [InlineData("sunu\0cu")]
    [InlineData("sunucu:80\0")]
    [InlineData("[::1]:80\0")]
    [InlineData("http://site.com/\0")]
    [InlineData("http://site.com/a\u0007b")]
    [InlineData("http://site.com/yol\u007f")]
    public void TryParse_Rejects(string? text)
    {
        Assert.False(EndpointParser.TryParse(text, out var endpoint));
        Assert.Null(endpoint);
    }

    [Fact]
    public void HostileInput_IsRefused_WithoutThrowingOrHanging()
    {
        string[] refused =
        [
            new(':', 10_000), new('.', 10_000), new('[', 10_000), new('%', 10_000), new('=', 10_000), new('1', 10_000), new(' ', 10_000),
            "a:" + new string('9', 10_000), "[" + new string(':', 10_000) + "]:80", "fe80::1%" + new string('%', 10_000),
            string.Concat(Enumerable.Repeat("a=", 5_000)), string.Concat(Enumerable.Repeat("a b ", 2_500)),
            "\ud800", "a\udc00b", "http://\ud83d", "\0", "\uffff", "[]:", "[:]:1", "::%", "http://[", "http://]", "http://[]:80/", "http://%", "http://[::1]x/",
        ];
        foreach (var input in refused)
        {
            Assert.False(EndpointParser.TryParse(input, out var endpoint));
            Assert.Null(endpoint);
            List<MonitorTarget> list = [];
            Assert.False(MonitorTargets.TryAdd(list, input, out var error));
            Assert.Equal(BadAddress, error);
            Assert.Empty(list);
        }

        // Kabul edilip edilmeyeceği burada önemli değil; yeter ki sonuç tutarlı olsun ve istisna çıkmasın.
        string[] huge =
        [
            new('a', 10_000), string.Join('.', Enumerable.Repeat("a", 5_000)), "Ad = " + new string('a', 10_000), new string('a', 10_000) + " = sunucu",
            "http://" + new string('a', 100_000) + ".com/", "https://a/" + new string('x', 100_000), "https://a/?" + new string('=', 10_000),
        ];
        foreach (var input in huge)
        {
            Assert.Equal(EndpointParser.TryParse(input, out var endpoint), endpoint is not null);
            List<MonitorTarget> list = [];
            Assert.Equal(MonitorTargets.TryAdd(list, input, out var error), error.Length == 0);
            Assert.Equal(error.Length == 0 ? 1 : 0, list.Count);
        }
    }

    /// <summary>Uygulama tr-TR altında çalışır; I/ı tuzağı ancak orada görünür.</summary>
    private static void InCulture(string name, Action test)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
        try { test(); }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    [InlineData("")]
    public void ParsingAndMatching_DoNotDependOnTheCurrentCulture(string culture) => InCulture(culture, () =>
    {
        // tr-TR'de "I" küçülünce "ı" olur; kültüre bakan bir karşılaştırma SITE ile site'yi ayrı adres sayardı.
        Assert.True(EndpointParser.TryParse("HTTPS://INTRANET.SIRKET.COM:8443/GIRIS", out var endpoint));
        Assert.Equal((ProbeKind.Http, "INTRANET.SIRKET.COM", 8443, "https://intranet.sirket.com:8443/GIRIS"),
            (endpoint.Kind, endpoint.Host, endpoint.Port, endpoint.Url?.AbsoluteUri));
        Assert.False(EndpointParser.TryParse("FILE://SUNUCU/PAYLASIM", out _));

        List<MonitorTarget> list = [new() { Name = "Site", Address = "site.sirket.com:443" }];
        Assert.False(MonitorTargets.TryAdd(list, "Kopya = SITE.SIRKET.COM:443", out var error));
        Assert.Equal("Bu adres zaten izleniyor.", error);
        Assert.True(MonitorTargets.TryAdd(list, "sıte.sirket.com:443", out _));   // noktasız ı başka bir harftir

        var board = Board(new MonitorTarget { Name = "İç ağ", Address = "intranet" });
        var typedInCaps = new MonitorTarget { Name = "İç ağ", Address = "INTRANET" };
        Probe(board, typedInCaps, Timeout);
        Assert.Equal(new MonitorEvent(board.Entries[0].Target, true, "İç ağ yanıt vermiyor", "intranet · zaman aşımı"), Probe(board, typedInCaps, Timeout));
        board.Sync([typedInCaps]);
        Assert.Equal((typedInCaps, MonitorStatus.Down), (board.Entries[0].Target, board.Entries[0].Status));

        Assert.Equal("1,2 sn", MonitorText.Latency(TimeSpan.FromMilliseconds(1234)));
        Assert.Equal("1 adresten 1 tanesi yanıt vermiyor", board.Summary);
    });

    private const string BadAddress = "Adres anlaşılamadı. Örnek: 192.168.1.1, sunucu:3389, https://site.com";

    [Theory]
    [InlineData("192.168.1.1", "192.168.1.1", "192.168.1.1")]
    [InlineData("  sunucu:3389  ", "sunucu:3389", "sunucu:3389")]
    [InlineData("[::1]:443", "[::1]:443", "[::1]:443")]
    [InlineData("https://Portal.Sirket.com:8443/durum", "Portal.Sirket.com", "https://Portal.Sirket.com:8443/durum")]
    [InlineData("https://x.com/?a=b", "x.com", "https://x.com/?a=b")]
    [InlineData("Yazıcı = 192.168.1.50", "Yazıcı", "192.168.1.50")]
    [InlineData("Uzak Masaüstü=sunucu:3389", "Uzak Masaüstü", "sunucu:3389")]
    [InlineData("  Site  =  https://x.com/?a=b  ", "Site", "https://x.com/?a=b")]
    [InlineData("a=b = sunucu", "a", null)]
    [InlineData(" = sunucu", "sunucu", "sunucu")]
    [InlineData("= https://site.com/yol", "site.com", "https://site.com/yol")]
    [InlineData("İç Ağ = 10.0.0.1", "İç Ağ", "10.0.0.1")]
    [InlineData("\tsunucu:80\r\n", "sunucu:80", "sunucu:80")]
    [InlineData("Yerel = [::1]:443", "Yerel", "[::1]:443")]
    [InlineData("fe80::1", "fe80::1", "fe80::1")]
    [InlineData("http://[::1]:8080/durum", "::1", "http://[::1]:8080/durum")]
    [InlineData("https://x.com/?a=b=c&d=e", "x.com", "https://x.com/?a=b=c&d=e")]
    [InlineData("Site=https://x.com/?a=b&c=d", "Site", "https://x.com/?a=b&c=d")]
    [InlineData("https://ÖRNEK.com/yol", "ÖRNEK.com", "https://ÖRNEK.com/yol")]
    [InlineData("Ad == sunucu", "Ad", null)]   // yalnızca ilk '=' ayırır
    [InlineData("Ad = sunucu = x", "Ad", null)]
    [InlineData("Ad = sunucu:80\0", "Ad", null)]
    [InlineData("www.site.com/giris?sonra=ana", "", null)]   // şeması unutulmuş adres; "ana" adlı sunucu sanılmamalı
    [InlineData("sunucu:80/yol?a=b", "", null)]
    [InlineData("Giriş / Çıkış = 10.0.0.1", "Giriş / Çıkış", "10.0.0.1")]   // boşluklu ad içinde '/' olabilir
    [InlineData("A\nB = sunucu", "", null)]   // ad bildirim başlığında görünür; denetim karakteri olamaz
    [InlineData("A\u0007 = sunucu", "", null)]
    public void TryAdd_ParsesOptionalName(string input, string name, string? address)
    {
        List<MonitorTarget> list = [];
        var added = MonitorTargets.TryAdd(list, input, out var error);

        if (address is null)
        {
            Assert.Equal((false, BadAddress), (added, error));
            Assert.Empty(list);
            return;
        }
        Assert.Equal((true, ""), (added, error));
        var target = Assert.Single(list);
        Assert.Equal((name, address), (target.Name, target.Address));
        Assert.True(EndpointParser.TryParse(target.Address, out _));   // kaydedilen adres yoklanırken yeniden çözülür
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sunucu 1")]
    [InlineData("Ad =")]
    [InlineData("=")]
    [InlineData("Ad = ftp://site.com")]
    [InlineData("sunucu:99999")]
    // Bozuk bir URL'nin sorgusundaki '=' ad ayracı sanılmaz; yoksa "y" adlı sunucu izlenirdi.
    [InlineData("https://site.com/a b?x=y")]
    [InlineData("ftp://site.com/?x=y")]
    public void TryAdd_InvalidAddress_ExplainsWithExamples(string? input)
    {
        List<MonitorTarget> list = [new() { Name = "Var olan", Address = "dc01" }];
        Assert.False(MonitorTargets.TryAdd(list, input, out var error));
        Assert.Equal(BadAddress, error);
        Assert.Single(list);
    }

    [Theory]
    [InlineData("sunucu:3389")]
    [InlineData("SUNUCU:3389")]
    [InlineData("Başka ad = Sunucu:3389")]
    [InlineData("  sunucu:3389\r\n")]
    [InlineData("RDP=sunucu:3389")]
    public void TryAdd_SameAddress_IsRejected(string input)
    {
        List<MonitorTarget> list = [new() { Name = "RDP", Address = "sunucu:3389" }];
        Assert.False(MonitorTargets.TryAdd(list, input, out var error));
        Assert.Equal("Bu adres zaten izleniyor.", error);
        Assert.Equal("RDP", Assert.Single(list).Name);
    }

    [Fact]
    public void TryAdd_SameHostDifferentPort_IsAnotherTarget()
    {
        List<MonitorTarget> list = [new() { Name = "RDP", Address = "sunucu:3389" }];
        Assert.True(MonitorTargets.TryAdd(list, "sunucu", out _));
        Assert.True(MonitorTargets.TryAdd(list, "sunucu:445", out _));
        Assert.Equal(["sunucu:3389", "sunucu", "sunucu:445"], list.Select(t => t.Address));
    }

    [Fact]
    public void TryAdd_SameUrlInAnotherCase_IsRejected()
    {
        List<MonitorTarget> list = [];
        Assert.True(MonitorTargets.TryAdd(list, "Portal = https://Portal.Sirket.com/Durum?a=b", out _));
        Assert.False(MonitorTargets.TryAdd(list, "HTTPS://PORTAL.SIRKET.COM/Durum?a=b", out var error));
        Assert.Equal("Bu adres zaten izleniyor.", error);
        Assert.True(MonitorTargets.TryAdd(list, "https://portal.sirket.com/durum?a=c", out _));
        Assert.Equal(2, list.Count);
    }

    [Fact]
    public void TryAdd_ListAlreadyOverTheLimit_StillRefuses()
    {
        // Elle düzenlenmiş ayar dosyası 30'u aşmış olabilir.
        var list = Enumerable.Range(1, 35).Select(i => new MonitorTarget { Name = $"s{i}", Address = $"10.0.1.{i}" }).ToList();
        Assert.False(MonitorTargets.TryAdd(list, "10.0.2.1", out var error));
        Assert.Equal("En çok 30 adres izlenebilir.", error);
        Assert.Equal(35, list.Count);
    }

    [Fact]
    public void TryAdd_StopsAtThirtyTargets()
    {
        List<MonitorTarget> list = [];
        for (var i = 1; i <= 30; i++) Assert.True(MonitorTargets.TryAdd(list, $"10.0.0.{i}", out _));

        Assert.False(MonitorTargets.TryAdd(list, "10.0.0.31", out var error));
        Assert.Equal("En çok 30 adres izlenebilir.", error);
        Assert.Equal(30, list.Count);

        // Dolu listede de asıl sorun söylenir: adres bozuksa ya da zaten varsa sınır mesajı yanıltır.
        Assert.False(MonitorTargets.TryAdd(list, "10.0.0.7", out error));
        Assert.Equal("Bu adres zaten izleniyor.", error);
        Assert.False(MonitorTargets.TryAdd(list, "sunucu 1", out error));
        Assert.Equal(BadAddress, error);
    }

    // ---- Durum panosu ----

    private static readonly ProbeResult Fast = new(true, TimeSpan.FromMilliseconds(12));
    private static readonly ProbeResult Timeout = new(false, default, "zaman aşımı");

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero));
    private readonly MonitorTarget _dc = new() { Name = "Etki alanı", Address = "dc01" };
    private readonly MonitorTarget _rdp = new() { Name = "RDP", Address = "sunucu:3389" };
    private readonly MonitorTarget _web = new() { Name = "Portal", Address = "https://portal.sirket.com" };

    private MonitorBoard Board(params MonitorTarget[] targets)
    {
        var board = new MonitorBoard(_time);
        board.Sync(targets);
        return board;
    }

    /// <summary>Uygulamanın yaptığı gibi: yoklamalar arasında zaman geçer.</summary>
    private MonitorEvent? Probe(MonitorBoard board, MonitorTarget target, ProbeResult result)
    {
        _time.Advance(TimeSpan.FromSeconds(30));
        return board.Report(target, result);
    }

    [Fact]
    public void Board_Empty_SaysSo()
    {
        var board = Board();
        Assert.Empty(board.Entries);
        Assert.Equal((0, "İzlenen adres yok"), (board.DownCount, board.Summary));
    }

    [Fact]
    public void Sync_AddsTargetsAsUnknown_InGivenOrder()
    {
        var board = Board(_rdp, _dc, _web);

        Assert.Equal([_rdp, _dc, _web], board.Entries.Select(e => e.Target));
        Assert.All(board.Entries, e =>
        {
            Assert.Equal((MonitorStatus.Unknown, null, null, _time.GetUtcNow()), (e.Status, e.Latency, e.Error, e.Since));
            Assert.Empty(e.History);
        });
        Assert.Equal((0, "Denetleniyor…"), (board.DownCount, board.Summary));
    }

    [Fact]
    public void FirstSuccess_MarksUp_Silently()
    {
        var board = Board(_dc);

        Assert.Null(Probe(board, _dc, Fast));

        var entry = board.Entries[0];
        Assert.Equal((MonitorStatus.Up, TimeSpan.FromMilliseconds(12), null, _time.GetUtcNow()), (entry.Status, entry.Latency, entry.Error, entry.Since));
        Assert.Equal("1 adres · hepsi erişilebilir", board.Summary);
    }

    [Fact]
    public void SingleFailure_BetweenSuccesses_ChangesNothingVisible()
    {
        var board = Board(_dc);
        Probe(board, _dc, Fast);
        var since = board.Entries[0].Since;

        // Kayıp tek paket alarm değildir; araya giren başarı sayacı sıfırlar.
        for (var i = 0; i < 3; i++)
        {
            Assert.Null(Probe(board, _dc, Timeout));
            Assert.Equal((MonitorStatus.Up, TimeSpan.FromMilliseconds(12), null, since),
                (board.Entries[0].Status, board.Entries[0].Latency, board.Entries[0].Error, board.Entries[0].Since));
            Assert.Null(Probe(board, _dc, Fast));
        }
        Assert.Equal(0, board.DownCount);
    }

    [Fact]
    public void ConsecutiveFailures_MarkDown_AndAnnounceOnce()
    {
        var board = Board(_dc, _rdp);
        Probe(board, _rdp, Fast);

        Assert.Null(Probe(board, _rdp, Timeout));
        var down = Probe(board, _rdp, Timeout);

        Assert.Equal(new MonitorEvent(_rdp, true, "RDP yanıt vermiyor", "sunucu:3389 · zaman aşımı"), down);
        var entry = board.Entries[1];
        // Kesinti, ilk yanıtsız yoklamadan başlar; kapalı sayıldığı andan değil.
        Assert.Equal((MonitorStatus.Down, "zaman aşımı", _time.GetUtcNow() - TimeSpan.FromSeconds(30)), (entry.Status, entry.Error, entry.Since));
        Assert.Equal(TimeSpan.FromMilliseconds(12), entry.Latency);   // son başarılı ölçüm
        Assert.Equal(1, board.DownCount);

        var since = entry.Since;
        Assert.Null(Probe(board, _rdp, new ProbeResult(false, default, "bağlantı reddedildi")));
        Assert.Equal((MonitorStatus.Down, "bağlantı reddedildi", since), (entry.Status, entry.Error, entry.Since));
    }

    [Fact]
    public void Unknown_GoesDown_AfterTheSameNumberOfFailures()
    {
        var board = Board(_web);

        Assert.Null(Probe(board, _web, new ProbeResult(false, default, "HTTP 503")));
        Assert.Equal((MonitorStatus.Unknown, "Denetleniyor…"), (board.Entries[0].Status, board.Summary));

        var down = Probe(board, _web, new ProbeResult(false, default, "HTTP 503"));
        Assert.Equal(new MonitorEvent(_web, true, "Portal yanıt vermiyor", "https://portal.sirket.com · HTTP 503"), down);
        Assert.Equal(2, MonitorBoard.FailuresBeforeDown);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Down_WithoutReason_ShowsOnlyTheAddress(string? error)
    {
        var board = Board(_dc);
        Probe(board, _dc, new ProbeResult(false, default, error));
        var down = Probe(board, _dc, new ProbeResult(false, default, error));

        Assert.Equal("dc01", down?.Detail);
        Assert.Null(board.Entries[0].Error);
    }

    [Theory]
    [InlineData(0, "0 sn kapalıydı")]
    [InlineData(45, "45 sn kapalıydı")]
    [InlineData(59.9, "59 sn kapalıydı")]
    [InlineData(60, "1 dk kapalıydı")]
    [InlineData(4 * 60 + 30, "4 dk kapalıydı")]
    [InlineData(59 * 60 + 59, "59 dk kapalıydı")]
    [InlineData(3600, "1 sa 0 dk kapalıydı")]
    [InlineData(2 * 3600 + 5 * 60 + 40, "2 sa 5 dk kapalıydı")]
    [InlineData(26 * 3600, "26 sa 0 dk kapalıydı")]
    public void Recovery_Announces_HowLongItWasDown(double seconds, string detail)
    {
        var board = Board(_dc);
        Probe(board, _dc, Fast);
        Probe(board, _dc, Timeout);         // süre buradan ölçülür,
        board.Report(_dc, Timeout);         // kapalı sayıldığı andan değil

        _time.Advance(TimeSpan.FromSeconds(seconds));
        var up = board.Report(_dc, new ProbeResult(true, TimeSpan.FromMilliseconds(40)));

        Assert.Equal(new MonitorEvent(_dc, false, "Etki alanı yeniden erişilebilir", detail), up);
        var entry = board.Entries[0];
        Assert.Equal((MonitorStatus.Up, TimeSpan.FromMilliseconds(40), null, _time.GetUtcNow()), (entry.Status, entry.Latency, entry.Error, entry.Since));
        Assert.Equal(0, board.DownCount);

        // Yeniden düşmesi için yine art arda hata gerekir.
        Assert.Null(Probe(board, _dc, Timeout));
        Assert.NotNull(Probe(board, _dc, Timeout));
    }

    [Fact]
    public void History_KeepsLastThirtyProbes_FailuresAsZero()
    {
        var board = Board(_dc);
        Probe(board, _dc, new ProbeResult(true, TimeSpan.FromMilliseconds(1.5)));
        Probe(board, _dc, Timeout);
        Probe(board, _dc, new ProbeResult(true, TimeSpan.FromMilliseconds(20)));
        Assert.Equal([1.5, 0, 20], board.Entries[0].History);

        for (var i = 1; i <= 30; i++) Probe(board, _dc, new ProbeResult(true, TimeSpan.FromMilliseconds(i)));
        Assert.Equal(Enumerable.Range(1, 30).Select(i => (double)i), board.Entries[0].History);
    }

    [Fact]
    public void Sync_KeepsStateOfUnchangedAddresses_AndFollowsTheNewOrder()
    {
        var board = Board(_dc, _rdp, _web);
        Probe(board, _dc, Fast);
        Probe(board, _rdp, Timeout);
        Probe(board, _rdp, Timeout);
        var rdpSince = board.Entries[1].Since;

        // Ayarlar yeniden yüklendi: nesneler yeni, RDP yeniden adlandırıldı, dc01 silindi, yazıcı eklendi.
        var printer = new MonitorTarget { Name = "Yazıcı", Address = "192.168.1.50" };
        var renamed = new MonitorTarget { Name = "Uzak masaüstü", Address = "SUNUCU:3389" };
        _time.Advance(TimeSpan.FromMinutes(1));
        board.Sync([printer, renamed, new MonitorTarget { Name = "Portal", Address = "https://portal.sirket.com" }]);

        Assert.Equal(["192.168.1.50", "SUNUCU:3389", "https://portal.sirket.com"], board.Entries.Select(e => e.Target.Address));
        Assert.Equal((MonitorStatus.Unknown, _time.GetUtcNow()), (board.Entries[0].Status, board.Entries[0].Since));
        Assert.Same(renamed, board.Entries[1].Target);
        Assert.Equal((MonitorStatus.Down, "zaman aşımı", rdpSince), (board.Entries[1].Status, board.Entries[1].Error, board.Entries[1].Since));
        Assert.Equal([0, 0], board.Entries[1].History);
        Assert.Equal("3 adresten 1 tanesi yanıt vermiyor", board.Summary);

        // Eski nesneyle gelen sonuç da adresinden tanınır; duyuru güncel adı taşır.
        var up = board.Report(_rdp, Fast);
        Assert.Equal(new MonitorEvent(renamed, false, "Uzak masaüstü yeniden erişilebilir", "1 dk kapalıydı"), up);   // 30 sn + 1 dk
    }

    [Fact]
    public void Report_ForRemovedTarget_IsIgnored()
    {
        var board = Board(_dc);
        Probe(board, _dc, Fast);

        Assert.Null(board.Report(_rdp, Timeout));
        Assert.Null(board.Report(_rdp, Timeout));

        var entry = Assert.Single(board.Entries);
        Assert.Equal((_dc, MonitorStatus.Up, 1), (entry.Target, entry.Status, entry.History.Count));
        Assert.Equal(0, board.DownCount);
    }

    [Fact]
    public void Sync_SameAddressTwice_IsOneEntry()
    {
        // Elle düzenlenmiş ayar dosyası: aynı adres iki satırda. İlki geçerlidir; çift sayım alarmı erkene çekerdi.
        var board = Board(_dc, new MonitorTarget { Name = "Kopya", Address = "DC01" }, _rdp);
        Assert.Equal([_dc, _rdp], board.Entries.Select(e => e.Target));
    }

    [Fact]
    public void Event_UsesAddress_WhenTargetHasNoName()
    {
        var nameless = new MonitorTarget { Name = " ", Address = "10.0.0.9" };
        var board = Board(nameless);
        Probe(board, nameless, Timeout);
        Assert.Equal("10.0.0.9 yanıt vermiyor", Probe(board, nameless, Timeout)?.Title);
        Assert.Equal("10.0.0.9 yeniden erişilebilir", Probe(board, nameless, Fast)?.Title);
    }

    [Fact]
    public void Summary_CountsDownTargets()
    {
        var board = Board(_dc, _rdp, _web);
        Probe(board, _dc, Fast);
        Assert.Equal("3 adres · 2 tanesi denetleniyor", board.Summary);   // bilinmeyene "erişilebilir" denmez
        Probe(board, _rdp, Fast);
        Probe(board, _web, Fast);
        Assert.Equal("3 adres · hepsi erişilebilir", board.Summary);

        foreach (var target in new[] { _rdp, _web, _rdp, _web }) Probe(board, target, Timeout);
        Assert.Equal((2, "3 adresten 2 tanesi yanıt vermiyor"), (board.DownCount, board.Summary));

        Probe(board, _web, Fast);
        Assert.Equal((1, "3 adresten 1 tanesi yanıt vermiyor"), (board.DownCount, board.Summary));
    }

    [Fact]
    public void Sync_SameTargetsAgain_ChangesNothing()
    {
        var board = Board(_dc, _rdp);
        Probe(board, _dc, Fast);
        Probe(board, _dc, Timeout);   // yarım kalan hata sayacı
        Probe(board, _rdp, Timeout);
        Probe(board, _rdp, Timeout);
        var before = board.Entries.Select(e => (e, e.Target, e.Status, e.Latency, e.Error, e.Since, e.History.Count)).ToList();

        _time.Advance(TimeSpan.FromMinutes(5));
        board.Sync([_dc, _rdp]);

        Assert.Equal(before, board.Entries.Select(e => (e, e.Target, e.Status, e.Latency, e.Error, e.Since, e.History.Count)));
        Assert.True(board.Report(_dc, Timeout)?.IsDown);   // sayaç Sync'te sıfırlanmadı
    }

    [Fact]
    public void Sync_RemovedThenAddedBack_StartsFresh()
    {
        var board = Board(_dc, _rdp);
        Probe(board, _dc, Timeout);
        Probe(board, _dc, Timeout);
        Assert.Equal((1, "2 adresten 1 tanesi yanıt vermiyor"), (board.DownCount, board.Summary));

        board.Sync([_rdp]);
        Assert.Equal((0, "Denetleniyor…"), (board.DownCount, board.Summary));
        Assert.Null(board.Report(_dc, Fast));   // yoklaması sürerken silindi: "yeniden erişilebilir" denmez

        _time.Advance(TimeSpan.FromMinutes(1));
        board.Sync([_rdp, _dc]);
        var entry = board.Entries[1];
        Assert.Equal((_dc, MonitorStatus.Unknown, null, null, _time.GetUtcNow()), (entry.Target, entry.Status, entry.Latency, entry.Error, entry.Since));
        Assert.Empty(entry.History);
        Assert.Null(Probe(board, _dc, Timeout));
        Assert.True(Probe(board, _dc, Timeout)?.IsDown);

        board.Sync([]);
        Assert.Equal((0, "İzlenen adres yok"), (board.DownCount, board.Summary));
    }

    [Fact]
    public void Sync_AddressEditedInPlace_StartsFresh()
    {
        // Ayar nesnesi değiştirilebilir: adres aynı nesnede düzeltilirse eski sunucunun durumu yenisine taşınmamalı.
        var board = Board(_dc, _rdp);
        Probe(board, _dc, Timeout);
        Probe(board, _dc, Timeout);
        Probe(board, _rdp, Fast);

        _dc.Address = "dc02";
        _time.Advance(TimeSpan.FromMinutes(1));
        board.Sync([_dc, _rdp]);

        var entry = board.Entries[0];
        Assert.Equal((_dc, MonitorStatus.Unknown, null, _time.GetUtcNow()), (entry.Target, entry.Status, entry.Error, entry.Since));
        Assert.Empty(entry.History);
        Assert.Equal((0, MonitorStatus.Up), (board.DownCount, board.Entries[1].Status));
        Assert.Null(Probe(board, _dc, Fast));   // hiç düşmemiş sunucu için "yeniden erişilebilir" duyurulmaz
    }

    [Fact]
    public void Sync_AddressesSwappedInPlace_FollowTheAddress()
    {
        var board = Board(_dc, _rdp);
        Probe(board, _dc, Fast);
        Probe(board, _rdp, Timeout);
        Probe(board, _rdp, Timeout);

        (_dc.Address, _rdp.Address) = (_rdp.Address, _dc.Address);
        board.Sync([_dc, _rdp]);

        // Durum adresle gider, ad güncel nesneden okunur.
        Assert.Equal([(_dc, MonitorStatus.Down), (_rdp, MonitorStatus.Up)], board.Entries.Select(e => (e.Target, e.Status)));
        Assert.Equal("Etki alanı yeniden erişilebilir", Probe(board, _dc, Fast)?.Title);
    }

    [Fact]
    public void Unknown_FailureThenSuccess_IsUp_AndTheCounterStartsOver()
    {
        var board = Board(_dc);
        Assert.Null(Probe(board, _dc, Timeout));
        Assert.Null(Probe(board, _dc, Fast));   // hiç düşmedi: "yeniden erişilebilir" denmez
        Assert.Null(Probe(board, _dc, Timeout));
        Assert.Equal((MonitorStatus.Up, null, 0), (board.Entries[0].Status, board.Entries[0].Error, board.DownCount));
        Assert.True(Probe(board, _dc, Timeout)?.IsDown);
    }

    [Fact]
    public void Reason_IsTrimmed_AndProbeWithoutResultCountsAsFailure()
    {
        var board = Board(_dc);
        Probe(board, _dc, default);
        var down = Probe(board, _dc, new ProbeResult(false, TimeSpan.FromSeconds(5), "  zaman aşımı\r\n"));

        Assert.Equal(new MonitorEvent(_dc, true, "Etki alanı yanıt vermiyor", "dc01 · zaman aşımı"), down);
        Assert.Equal(("zaman aşımı", null), (board.Entries[0].Error, board.Entries[0].Latency));
        Assert.Equal([0, 0], board.Entries[0].History);   // başarısız yoklamanın süresi grafiğe girmez
    }

    [Fact]
    public void History_IsCapped_WhileDownToo()
    {
        var board = Board(_dc);
        Probe(board, _dc, Fast);
        for (var i = 0; i < 40; i++) Probe(board, _dc, Timeout);
        Assert.Equal(Enumerable.Repeat(0.0, 30), board.Entries[0].History);

        Probe(board, _dc, Fast);
        Assert.Equal((30, 12.0), (board.Entries[0].History.Count, board.Entries[0].History[^1]));
    }

    private sealed class AdjustableClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Recovery_AfterTheClockWasSetBack_DoesNotShowNegativeTime()
    {
        var clock = new AdjustableClock();
        var board = new MonitorBoard(clock);
        board.Sync([_dc]);
        board.Report(_dc, Timeout);
        board.Report(_dc, Timeout);

        clock.Now -= TimeSpan.FromHours(1);   // saat eşitlemesi
        Assert.Equal("0 sn kapalıydı", board.Report(_dc, Fast)?.Detail);
        Assert.Equal(clock.Now, board.Entries[0].Since);
    }

    [Fact]
    public void FailuresTooCloseTogether_CountAsOne()
    {
        // Liste değişince ya da "şimdi denetle" ile art arda tur yapılır; kısa bir kesinti iki hata sayılmasın.
        var board = new MonitorBoard(_time, TimeSpan.FromSeconds(8));
        board.Sync([_dc]);
        board.Report(_dc, Fast);
        Assert.Null(board.Report(_dc, Timeout));
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Null(board.Report(_dc, Timeout));
        Assert.Equal(MonitorStatus.Up, board.Entries[0].Status);
        _time.Advance(TimeSpan.FromSeconds(6));
        Assert.True(board.Report(_dc, Timeout)?.IsDown);
    }

    [Fact]
    public void Announce_KeepsASingleChangeAsIs_AndGathersABurst()
    {
        MonitorEvent Down(string name) => new(new MonitorTarget { Name = name, Address = name }, true, $"{name} yanıt vermiyor", $"{name} · zaman aşımı");
        MonitorEvent Up(string name) => new(new MonitorTarget { Name = "", Address = name }, false, $"{name} yeniden erişilebilir", "2 dk kapalıydı");

        Assert.Empty(MonitorText.Announce([]));
        Assert.Equal([("a yanıt vermiyor", "a · zaman aşımı")], MonitorText.Announce([Down("a")]));
        // Aynı turda hem düşen hem dönen varsa önce düşenler; ada en çok üç mesaj tuttuğu için tek tek duyurulmaz.
        Assert.Equal(
            [("3 adres yanıt vermiyor", "a, b, c"), ("2 adres yeniden erişilebilir", "x, y")],
            MonitorText.Announce([Up("x"), Down("a"), Down("b"), Up("y"), Down("c")]));
    }

    [Theory]
    [InlineData("sunucu:80", "SUNUCU:080", true)]
    [InlineData("[::1]", "::1", true)]
    [InlineData("http://site", "HTTP://Site/", true)]
    [InlineData("http://site", "http://site:80/", true)]
    [InlineData("site.com", "site.com.", false)]                          // sondaki nokta sonek aramasını kapatır
    [InlineData("https://x/Health", "https://x/health", false)]
    [InlineData("https://x/", "http://x/", false)]
    [InlineData("sunucu", "sunucu:80", false)]
    public void Key_TellsWhetherTwoAddressesAreTheSamePlace(string first, string second, bool same)
    {
        Assert.Equal(same, EndpointParser.Key(first) == EndpointParser.Key(second));

        List<MonitorTarget> list = [];
        Assert.True(MonitorTargets.TryAdd(list, first, out _));
        Assert.Equal(!same, MonitorTargets.TryAdd(list, second, out _));
        Assert.Equal(same ? 1 : 2, Board([new() { Address = first }, new() { Address = second }]).Entries.Count);
    }

    [Fact]
    public void Summary_WaitingTargets_DoNotHideTheDownOne()
    {
        var board = Board(_dc, _rdp, _web);
        Probe(board, _rdp, Timeout);
        Assert.Equal("Denetleniyor…", board.Summary);   // tek hata henüz bir şey söylemez
        Probe(board, _rdp, Timeout);
        Assert.Equal((1, "3 adresten 1 tanesi yanıt vermiyor"), (board.DownCount, board.Summary));

        board.Sync([_rdp]);
        Assert.Equal((1, "1 adresten 1 tanesi yanıt vermiyor"), (board.DownCount, board.Summary));
    }

    [Fact]
    public void Texts_AreSpelledWithTheExactCharacters()
    {
        // Kaynak dosyada benzer görünen karakterler (". . .", "*", "i") gözden kaçar; kod noktaları burada sabitlenir.
        Assert.Equal("Adres anla\u015f\u0131lamad\u0131. \u00d6rnek: 192.168.1.1, sunucu:3389, https://site.com", BadAddress);
        List<MonitorTarget> list = [new() { Name = "dc", Address = "dc01" }];
        MonitorTargets.TryAdd(list, "dc01", out var duplicate);
        Assert.Equal("Bu adres zaten izleniyor.", duplicate);
        while (list.Count < 30) MonitorTargets.TryAdd(list, $"10.0.0.{list.Count}", out _);
        MonitorTargets.TryAdd(list, "dc02", out var full);
        Assert.Equal("En \u00e7ok 30 adres izlenebilir.", full);

        Assert.Equal("\u0130zlenen adres yok", Board().Summary);
        var board = Board(_dc);
        var entry = board.Entries[0];
        Assert.Equal(("Denetleniyor\u2026", "Denetleniyor\u2026"), (board.Summary, MonitorText.Status(entry, _time.GetUtcNow())));
        Probe(board, _dc, Fast);
        Assert.Equal(("1 adres \u00b7 hepsi eri\u015filebilir", "Eri\u015filebilir \u00b7 12 ms"), (board.Summary, MonitorText.Status(entry, _time.GetUtcNow())));
        Probe(board, _dc, Timeout);
        Assert.Equal(new MonitorEvent(_dc, true, "Etki alan\u0131 yan\u0131t vermiyor", "dc01 \u00b7 zaman a\u015f\u0131m\u0131"), board.Report(_dc, Timeout));
        Assert.Equal(("1 adresten 1 tanesi yan\u0131t vermiyor", "Yan\u0131t vermiyor \u00b7 0 sn \u00b7 zaman a\u015f\u0131m\u0131"),
            (board.Summary, MonitorText.Status(entry, _time.GetUtcNow())));
        _time.Advance(TimeSpan.FromHours(2));
        Assert.Equal(new MonitorEvent(_dc, false, "Etki alan\u0131 yeniden eri\u015filebilir", "2 sa 0 dk kapal\u0131yd\u0131"), board.Report(_dc, Fast));
    }

    // ---- Yazılar ----

    [Theory]
    [InlineData(0, "<1 ms")]
    [InlineData(0.4, "<1 ms")]
    [InlineData(0.9, "<1 ms")]
    [InlineData(1, "1 ms")]
    [InlineData(12, "12 ms")]
    [InlineData(12.6, "13 ms")]
    [InlineData(850, "850 ms")]
    [InlineData(999.4, "999 ms")]
    [InlineData(999.6, "1,0 sn")]   // "1000 ms" diye bir şey görünmez
    [InlineData(1000, "1,0 sn")]
    [InlineData(1234, "1,2 sn")]
    [InlineData(12500, "12,5 sn")]
    [InlineData(-5, "<1 ms")]
    [InlineData(0.9999, "<1 ms")]
    [InlineData(1.4, "1 ms")]
    [InlineData(999.5, "1,0 sn")]
    [InlineData(1049, "1,0 sn")]
    [InlineData(1050, "1,1 sn")]
    [InlineData(30_000, "30,0 sn")]
    public void Latency_SwitchesToSecondsFromOneSecond(double ms, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try { Assert.Equal(expected, MonitorText.Latency(TimeSpan.FromMilliseconds(ms))); }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void Status_DescribesEachState()
    {
        var board = Board(_dc);
        var entry = board.Entries[0];
        Assert.Equal("Denetleniyor…", MonitorText.Status(entry, _time.GetUtcNow()));

        Probe(board, _dc, Fast);
        Assert.Equal("Erişilebilir · 12 ms", MonitorText.Status(entry, _time.GetUtcNow()));

        Probe(board, _dc, Timeout);
        Assert.Equal("Erişilebilir · 12 ms", MonitorText.Status(entry, _time.GetUtcNow()));

        board.Report(_dc, Timeout);
        Assert.Equal("Yanıt vermiyor · 0 sn · zaman aşımı", MonitorText.Status(entry, _time.GetUtcNow()));
        Assert.Equal("Yanıt vermiyor · 4 dk · zaman aşımı", MonitorText.Status(entry, _time.GetUtcNow().AddMinutes(4.5)));
        Assert.Equal("Yanıt vermiyor · 3 sa 0 dk · zaman aşımı", MonitorText.Status(entry, _time.GetUtcNow().AddHours(3)));
        // Saat geri alındıysa eksi süre yazılmaz.
        Assert.Equal("Yanıt vermiyor · 0 sn · zaman aşımı", MonitorText.Status(entry, _time.GetUtcNow().AddMinutes(-5)));

        Probe(board, _dc, new ProbeResult(false, default));
        Assert.Equal("Yanıt vermiyor · 30 sn", MonitorText.Status(entry, _time.GetUtcNow()));
    }

    [Fact]
    public void Latency_ExtremeValues_DoNotThrow()
    {
        Assert.Equal("<1 ms", MonitorText.Latency(TimeSpan.MinValue));
        Assert.EndsWith(" sn", MonitorText.Latency(TimeSpan.MaxValue));
    }

    [Fact]
    public void Status_MeasuresDowntime_WhateverTheOffsetOfNow()
    {
        var board = Board(_dc);
        var entry = board.Entries[0];
        Probe(board, _dc, new ProbeResult(true, TimeSpan.Zero));   // yerel ağda ping 0 ms döner
        Assert.Equal("Erişilebilir · <1 ms", MonitorText.Status(entry, _time.GetUtcNow()));

        Probe(board, _dc, Timeout);
        board.Report(_dc, Timeout);
        var localNow = _time.GetUtcNow().AddSeconds(59).ToOffset(TimeSpan.FromHours(3));   // Türkiye saati
        Assert.Equal("Yanıt vermiyor · 59 sn · zaman aşımı", MonitorText.Status(entry, localNow));
        Assert.Equal("Yanıt vermiyor · 1 dk · zaman aşımı", MonitorText.Status(entry, localNow.AddSeconds(1)));
        Assert.Equal("Yanıt vermiyor · 59 dk · zaman aşımı", MonitorText.Status(entry, localNow.AddSeconds(-59).AddSeconds(3599)));
        Assert.Equal("Yanıt vermiyor · 49 sa 30 dk · zaman aşımı", MonitorText.Status(entry, localNow.AddSeconds(-59).AddHours(49.5)));
    }
}
