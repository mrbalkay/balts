using System.Globalization;
using YuzerAda.Core.Net;

namespace YuzerAda.Core.Tests;

public class NetToolsTests
{
    [Theory]
    [InlineData(24, "255.255.255.0")]
    [InlineData(0, "0.0.0.0")]
    [InlineData(32, "255.255.255.255")]
    [InlineData(23, "255.255.254.0")]
    [InlineData(8, "255.0.0.0")]
    [InlineData(30, "255.255.255.252")]
    [InlineData(-1, "")]
    [InlineData(33, "")]
    [InlineData(64, "")]
    public void Mask_IsDottedIPv4(int prefix, string expected) => Assert.Equal(expected, NetReport.Mask(prefix));

    [Fact]
    public void PortName_KnowsEveryCommonPort()
    {
        Assert.Equal([21, 22, 25, 53, 80, 135, 139, 443, 445, 1433, 3306, 3389, 5985, 8080], NetQuery.CommonPorts);
        Assert.Equal(
            ["FTP", "SSH", "SMTP", "DNS", "HTTP", "RPC", "NetBIOS", "HTTPS", "SMB", "SQL Server", "MySQL", "RDP", "WinRM", "HTTP (8080)"],
            NetQuery.CommonPorts.Select(NetQuery.PortName));
    }

    [Theory]
    [InlineData(8443)]
    [InlineData(0)]
    [InlineData(-1)]
    public void PortName_IsEmptyForOtherPorts(int port) => Assert.Equal("", NetQuery.PortName(port));

    [Theory]
    [InlineData(443, true, 12, "443 HTTPS: açık · 12 ms")]
    [InlineData(3389, false, 0, "3389 RDP: kapalı")]
    [InlineData(8443, true, 3, "8443: açık · 3 ms")]
    [InlineData(8443, false, 2000, "8443: kapalı")]
    [InlineData(1433, true, 0, "1433 SQL Server: açık · <1 ms")]
    public void Port_ShowsNameAndState(int port, bool open, long ms, string expected) =>
        Assert.Equal(expected, NetReport.Port(port, open, ms));

    [Fact]
    public void Hop_AlignsTtl()
    {
        Assert.Equal(" 1  192.168.1.1  2 ms", NetReport.Hop(1, "192.168.1.1", 2));
        Assert.Equal("12  8.8.8.8  41 ms", NetReport.Hop(12, "8.8.8.8", 41));
        Assert.Equal(" 2  10.0.0.1  <1 ms", NetReport.Hop(2, "10.0.0.1", 0));
    }

    [Fact]
    public void Hop_WithoutAddress_IsTimeout()
    {
        Assert.Equal(" 3  *  zaman aşımı", NetReport.Hop(3, null, null));
        Assert.Equal("10  *  zaman aşımı", NetReport.Hop(10, null, 4000));
    }

    [Fact]
    public void Hop_WithoutTime_ShowsOnlyAddress() => Assert.Equal(" 4  10.0.0.1", NetReport.Hop(4, "10.0.0.1", null));

    [Fact]
    public void Ping_SummarizesReplies() =>
        Assert.Equal(
            "ornek.com [93.184.216.34]\n4 gönderildi, 3 alındı, %25 kayıp\nen az 11 ms · ortalama 15 ms · en çok 20 ms",
            NetReport.Ping("ornek.com", "93.184.216.34", [11, null, 20, 14]));

    [Theory]
    [InlineData(null)]
    [InlineData("10.0.0.5")]
    [InlineData("FE80::1")]
    public void Ping_OmitsAddress_WhenItAddsNothing(string? address)
    {
        var host = address?.ToLowerInvariant() ?? "sunucu";
        Assert.Equal($"{host}\n1 gönderildi, 1 alındı, %0 kayıp\nen az 7 ms · ortalama 7 ms · en çok 7 ms", NetReport.Ping(host, address, [7]));
    }

    [Fact]
    public void Ping_NoReply() =>
        Assert.Equal("sunucu [10.0.0.9]\n4 gönderildi, 0 alındı, %100 kayıp\nYanıt yok", NetReport.Ping("sunucu", "10.0.0.9", [null, null, null, null]));

    [Fact]
    public void Ping_NothingSent_IsJustTheHeader()
    {
        Assert.Equal("sunucu [10.0.0.9]", NetReport.Ping("sunucu", "10.0.0.9", []));
        Assert.Equal("sunucu", NetReport.Ping("sunucu", null, []));
    }

    [Fact]
    public void Ping_SubMillisecond_PrintsLessThanOne()
    {
        Assert.Equal("a\n3 gönderildi, 3 alındı, %0 kayıp\nen az <1 ms · ortalama <1 ms · en çok 1 ms", NetReport.Ping("a", null, [0, 0, 1]));
        Assert.Equal("a\n2 gönderildi, 2 alındı, %0 kayıp\nen az <1 ms · ortalama <1 ms · en çok <1 ms", NetReport.Ping("a", null, [0, 0]));
    }

    [Fact]
    public void Ping_RoundsAverageAndLoss_HalfUp()
    {
        // Ortalama 2,5 ms → 3; kayıp 1/8 = %12,5 → %13.
        Assert.Equal("a\n2 gönderildi, 2 alındı, %0 kayıp\nen az 2 ms · ortalama 3 ms · en çok 3 ms", NetReport.Ping("a", null, [2, 3]));
        Assert.Equal(
            "a\n8 gönderildi, 7 alındı, %13 kayıp\nen az 5 ms · ortalama 5 ms · en çok 5 ms",
            NetReport.Ping("a", null, [5, 5, 5, 5, 5, 5, 5, null]));
        Assert.Equal("a\n3 gönderildi, 1 alındı, %67 kayıp\nen az 5 ms · ortalama 5 ms · en çok 5 ms", NetReport.Ping("a", null, [null, 5, null]));
    }

    [Fact]
    public void Dns_ListsAddressesThenNames() =>
        Assert.Equal(
            "ornek.com\n  93.184.216.34\n  2606:2800:220:1::1\nAdlar:\n  www.ornek.com\n  cdn.ornek.net",
            NetReport.Dns("ornek.com", ["93.184.216.34", "2606:2800:220:1::1"], ["www.ornek.com", "cdn.ornek.net"]));

    [Fact]
    public void Dns_LeavesOutEmptySections()
    {
        Assert.Equal("ornek.com\n  10.0.0.1", NetReport.Dns("ornek.com", ["10.0.0.1"], []));
        Assert.Equal("10.0.0.1\nAdlar:\n  dc01.sirket.local", NetReport.Dns("10.0.0.1", [], ["dc01.sirket.local"]));
        Assert.Equal("yok.ornek\nKayıt bulunamadı", NetReport.Dns("yok.ornek", [], []));
    }

    [Fact]
    public void Adapter_Full() =>
        Assert.Equal(
            "Ethernet\n  IP: 192.168.1.20/24 (255.255.255.0)\n  Ağ geçidi: 192.168.1.1\n  DNS: 192.168.1.1, 8.8.8.8\n  MAC: AA-BB-CC-DD-EE-FF",
            NetReport.Adapter(new AdapterInfo("Ethernet", "192.168.1.20", 24, "192.168.1.1", ["192.168.1.1", "8.8.8.8"], "AA-BB-CC-DD-EE-FF")));

    [Fact]
    public void Adapter_LeavesOutWhatIsMissing()
    {
        Assert.Equal("Wi-Fi\n  IP: 10.0.0.7/8 (255.0.0.0)", NetReport.Adapter(new AdapterInfo("Wi-Fi", "10.0.0.7", 8, null, [], null)));
        Assert.Equal("Wi-Fi\n  IP: 10.0.0.7/8 (255.0.0.0)", NetReport.Adapter(new AdapterInfo("Wi-Fi", "10.0.0.7", 8, " ", [], "")));
        Assert.Equal("Bluetooth\n  MAC: aa:bb:cc:dd:ee:ff", NetReport.Adapter(new AdapterInfo("Bluetooth", "", 0, null, [], "aa:bb:cc:dd:ee:ff")));
    }

    [Fact]
    public void Adapter_MaskOnlyForIPv4()
    {
        Assert.Equal("Ethernet\n  IP: fe80::1c2d/64", NetReport.Adapter(new AdapterInfo("Ethernet", "fe80::1c2d", 64, null, [], null)));
        Assert.Equal("Ethernet\n  IP: 2001:db8::5/24", NetReport.Adapter(new AdapterInfo("Ethernet", "2001:db8::5", 24, null, [], null)));
        Assert.Equal("Ethernet\n  IP: 10.0.0.7/40", NetReport.Adapter(new AdapterInfo("Ethernet", "10.0.0.7", 40, null, [], null)));
    }

    [Theory]
    [InlineData("ornek.com", "ornek.com")]
    [InlineData("  ornek.com\t", "ornek.com")]
    [InlineData("sunucu-01", "sunucu-01")]
    [InlineData("dc_01.sirket.local", "dc_01.sirket.local")]
    [InlineData("müşteri.şirket.com.tr", "müşteri.şirket.com.tr")]
    [InlineData("İSTANBUL-PC", "İSTANBUL-PC")]
    [InlineData("192.168.1.10", "192.168.1.10")]
    public void Host_AcceptsNamesAndAddresses(string text, string expected) => Assert.Equal(expected, NetQuery.Host(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a b")]
    [InlineData("ornek .com")]
    [InlineData("a..b")]
    [InlineData(".ornek.com")]
    [InlineData(".")]
    [InlineData("ornek!com")]
    [InlineData("ornek.com,80")]
    [InlineData("*")]
    public void Host_RejectsWhatIsNotAHost(string? text) => Assert.Null(NetQuery.Host(text));

    [Theory]
    [InlineData("https://ornek.com:8443/a?b#c", "ornek.com")]
    [InlineData("HTTPS://Ornek.COM/", "Ornek.COM")]
    [InlineData("http://ornek.com", "ornek.com")]
    [InlineData("http://kullanici:parola@ornek.com/x", "ornek.com")]
    [InlineData("kullanici@ornek.com", "ornek.com")]
    [InlineData("ornek.com:443", "ornek.com")]
    [InlineData("192.168.1.10:3389", "192.168.1.10")]
    [InlineData("ornek.com/yol/alt", "ornek.com")]
    [InlineData("ornek.com?x=1", "ornek.com")]
    [InlineData("ornek.com#bolum", "ornek.com")]
    [InlineData("ornek.com/git?u=http://baska.com", "ornek.com")]
    [InlineData("ftp://dosya.ornek.com/a.zip", "dosya.ornek.com")]
    public void Host_StripsEverythingAroundTheHost(string text, string expected) => Assert.Equal(expected, NetQuery.Host(text));

    [Theory]
    [InlineData(@"\\sunucu\paylasim\klasor", "sunucu")]
    [InlineData(@"\\sunucu", "sunucu")]
    [InlineData(@"\\10.0.0.5\c$", "10.0.0.5")]
    public void Host_ReadsUncPath(string text, string expected) => Assert.Equal(expected, NetQuery.Host(text));

    [Theory]
    [InlineData("[::1]:80", "::1")]
    [InlineData("[::1]", "::1")]
    [InlineData("::1", "::1")]
    [InlineData("fe80::1", "fe80::1")]
    [InlineData("fe80::1%12", "fe80::1%12")]
    [InlineData("2001:db8::8a2e:370:7334", "2001:db8::8a2e:370:7334")]
    [InlineData("::ffff:10.0.0.1", "::ffff:10.0.0.1")]
    [InlineData("http://[2001:db8::1]:8080/x", "2001:db8::1")]
    [InlineData("fe80::1/64", "fe80::1")]
    public void Host_IPv6(string text, string expected) => Assert.Equal(expected, NetQuery.Host(text));

    [Theory]
    [InlineData("ornek.com:")]
    [InlineData("ornek.com:abc")]
    [InlineData("ornek.com:80,443")]
    [InlineData("ornek.com:80:90")]
    [InlineData("https://ornek.com/a b")]
    [InlineData("https://")]
    [InlineData("://ornek.com")]
    [InlineData("ht!tp://ornek.com")]
    [InlineData("1http://ornek.com")]
    [InlineData("kullanici@")]
    [InlineData("/yol")]
    [InlineData("[::1")]
    [InlineData("::1]:80")]
    [InlineData("[::1]80")]
    [InlineData("[ornek.com]")]
    [InlineData("[10.0.0.1]:80")]
    [InlineData("[]")]
    [InlineData("[[::1]]")]
    [InlineData("[[::1]:80")]
    [InlineData("1::2::3")]
    [InlineData("fe80::zz")]
    [InlineData("12:34")]
    public void Host_RejectsMalformedAddresses(string text) => Assert.Null(NetQuery.Host(text));

    [Theory]
    [InlineData("-t")]
    [InlineData("-sunucu")]
    [InlineData("sunucu-")]
    [InlineData("ornek-.com")]
    [InlineData("192.168.1.999")]
    [InlineData("256.1.1.1")]
    [InlineData("10.1")]
    [InlineData("1.2.3.4.5")]
    [InlineData("12345")]
    [InlineData("010.0.0.1")]
    [InlineData("ornek.123")]
    public void Host_RejectsNamesThatCannotResolve(string text) => Assert.Null(NetQuery.Host(text));

    [Fact]
    public void Host_LimitsLength()
    {
        var label = new string('a', 49) + ".";
        Assert.NotNull(NetQuery.Host(string.Concat(Enumerable.Repeat(label, 5)) + "abc"));    // 253
        Assert.Null(NetQuery.Host(string.Concat(Enumerable.Repeat(label, 5)) + "abcd"));      // 254
    }

    [Theory]
    [InlineData("ornek.com:443", "ornek.com", new[] { 443 })]
    [InlineData("ornek.com:80,443", "ornek.com", new[] { 80, 443 })]
    [InlineData("ornek.com 80 443", "ornek.com", new[] { 80, 443 })]
    [InlineData("ornek.com:8000-8003", "ornek.com", new[] { 8000, 8001, 8002, 8003 })]
    [InlineData("ornek.com 22,80-82", "ornek.com", new[] { 22, 80, 81, 82 })]
    [InlineData("  10.0.0.5\t3389  ", "10.0.0.5", new[] { 3389 })]
    [InlineData("kullanici@sunucu:22", "sunucu", new[] { 22 })]
    public void Ports_ReadsHostAndPorts(string text, string host, int[] ports) => AssertPorts(host, ports, NetQuery.Ports(text));

    [Theory]
    [InlineData("ornek.com")]
    [InlineData("10.0.0.5")]
    [InlineData("fe80::1")]
    [InlineData("[::1]")]
    [InlineData(@"\\sunucu\paylasim")]
    [InlineData("rdp://ornek.com")]
    public void Ports_WithoutPorts_UsesCommonPorts(string text)
    {
        var query = NetQuery.Ports(text);
        Assert.NotNull(query);
        Assert.Same(NetQuery.CommonPorts, query.Ports);
        Assert.Equal(NetQuery.Host(text), query.Host);
    }

    [Theory]
    [InlineData("https://ornek.com", "ornek.com", 443)]
    [InlineData("HTTPS://ornek.com/", "ornek.com", 443)]
    [InlineData("http://x", "x", 80)]
    [InlineData("http://ornek.com:8080/x", "ornek.com", 8080)]
    [InlineData("https://ornek.com 8443", "ornek.com", 8443)]
    [InlineData("ftp://dosya.ornek.com/a.zip", "dosya.ornek.com", 21)]
    [InlineData("ssh://kullanici@sunucu", "sunucu", 22)]
    [InlineData("http://[2001:db8::1]/", "2001:db8::1", 80)]
    public void Ports_FromUrl_UsesItsPort(string text, string host, int port) => AssertPorts(host, [port], NetQuery.Ports(text));

    [Theory]
    [InlineData("[::1]:80", "::1", new[] { 80 })]
    [InlineData("[::1]:80,443", "::1", new[] { 80, 443 })]
    [InlineData("[::1] 22", "::1", new[] { 22 })]
    [InlineData("fe80::1 3389", "fe80::1", new[] { 3389 })]
    public void Ports_IPv6_NeedsBracketsToCarryPort(string text, string host, int[] ports) => AssertPorts(host, ports, NetQuery.Ports(text));

    [Theory]
    [InlineData("h 443,80,443,79-81", new[] { 79, 80, 81, 443 })]
    [InlineData("h:443 80 443", new[] { 80, 443 })]
    [InlineData("h:80-80", new[] { 80 })]
    [InlineData("h:1", new[] { 1 })]
    [InlineData("h:65535", new[] { 65535 })]
    [InlineData("h:080", new[] { 80 })]
    public void Ports_AreDistinctAndSorted(string text, int[] ports) => AssertPorts("h", ports, NetQuery.Ports(text));

    [Theory]
    [InlineData("h 80, 443", new[] { 80, 443 })]
    [InlineData("h:80,443,", new[] { 80, 443 })]
    [InlineData("h: 443", new[] { 443 })]
    public void Ports_ToleratesStraySeparators(string text, int[] ports) => AssertPorts("h", ports, NetQuery.Ports(text));

    [Fact]
    public void Ports_AtMost64()
    {
        AssertPorts("h", Enumerable.Range(1, 64), NetQuery.Ports("h:1-64"));
        AssertPorts("h", Enumerable.Range(1, 64), NetQuery.Ports("h 1-40,30-64,64"));
        Assert.Null(NetQuery.Ports("h:1-65"));
        Assert.Null(NetQuery.Ports("h 1-64,8080"));
        Assert.Null(NetQuery.Ports("h:1-65535"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("h:")]
    [InlineData("h:,")]
    [InlineData("h:0")]
    [InlineData("h:65536")]
    [InlineData("h:99999999999999999999")]
    [InlineData("h:abc")]
    [InlineData("h 80 abc")]
    [InlineData("a b")]
    [InlineData("h:80-")]
    [InlineData("h:-80")]
    [InlineData("h:80-79")]
    [InlineData("h:80-90-100")]
    [InlineData("h 80 - 82")]
    [InlineData("h 80;443")]
    [InlineData("h:+80")]
    [InlineData("h:80.5")]
    [InlineData("h:٨٠")]
    [InlineData("h:80:443")]
    [InlineData("a..b 80")]
    [InlineData("-t 80")]
    [InlineData("https://ornek.com:abc/")]
    [InlineData("https://ornek.com:/")]
    [InlineData("ht!tp://ornek.com")]
    [InlineData("::1]:80")]
    [InlineData("[::1]80")]
    public void Ports_RejectsMalformedInput(string? text) => Assert.Null(NetQuery.Ports(text));

    // ---- Bağımsız sınama: şartnamede olup sınanmamış davranışlar ve zorlayıcı girdiler ----

    [Theory]
    [InlineData("fe80::1%")]
    [InlineData("fe80::1%;calc")]
    [InlineData("fe80::1%a&b")]
    [InlineData("fe80::1%1|x")]
    [InlineData("fe80::1%-t")]
    [InlineData("fe80::1%\"")]
    [InlineData("fe80::1%$x")]
    [InlineData("::1%1%2")]
    [InlineData("::1%１２")]
    [InlineData("::1%ı")]
    [InlineData("[::1%1&x]")]
    [InlineData("[::1%]:80")]
    [InlineData("http://[fe80::1%;x]/")]
    public void Host_RejectsIPv6ScopeThatIsNotAnInterface(string text)
    {
        Assert.Null(NetQuery.Host(text));
        Assert.Null(NetQuery.Ports(text));
    }

    [Theory]
    [InlineData("fe80::1%12", "fe80::1%12")]
    [InlineData("fe80::1%eth0", "fe80::1%eth0")]
    [InlineData("[fe80::1%12]:80", "fe80::1%12")]
    [InlineData("fe80::1%12/64", "fe80::1%12")]
    public void Host_KeepsIPv6InterfaceScope(string text, string expected) => Assert.Equal(expected, NetQuery.Host(text));

    [Theory]
    [InlineData("mu\u0308s\u0327teri.com")]     // ayrışık (NFD) yazılmış "müşteri"
    [InlineData("i\u0307stanbul-pc")]           // "İSTANBUL-PC" Türkçe dışı kurallarla küçültülünce
    [InlineData("भारत.com")]
    public void Host_AcceptsLettersWrittenWithCombiningMarks(string text)
    {
        Assert.Equal(text, NetQuery.Host(text));
        Assert.Equal(text, NetQuery.Ports(text + ":80")?.Host);
    }

    [Theory]
    [InlineData("ornek.com\u200b")]     // sıfır genişlikli boşluk
    [InlineData("\ufeffornek.com")]     // BOM
    [InlineData("orne\u00adk.com")]     // isteğe bağlı tire
    [InlineData("ornek.com\0")]
    [InlineData("\0")]
    [InlineData("ornek。com")]
    [InlineData("😀.com")]
    [InlineData("ornek.com\n10.0.0.1")]
    public void Host_RejectsInvisibleAndControlCharacters(string text)
    {
        Assert.Null(NetQuery.Host(text));
        Assert.Null(NetQuery.Ports(text));
    }

    [Fact]
    public void Host_TrimsEveryKindOfWhitespace()
    {
        Assert.Equal("ornek.com", NetQuery.Host("\u00a0ornek.com\u00a0\r\n"));
        AssertPorts("ornek.com", [80, 443], NetQuery.Ports("\u00a0ornek.com\u00a080\r\n443\t"));
    }

    [Theory]
    [InlineData("0.0.0.0", "0.0.0.0")]
    [InlineData("255.255.255.255", "255.255.255.255")]
    [InlineData("1.2.3.4:5", "1.2.3.4")]
    [InlineData("sunucu01", "sunucu01")]
    [InlineData("3com.com", "3com.com")]
    [InlineData("_dmarc.ornek.com", "_dmarc.ornek.com")]
    [InlineData("xn--mteri-kva.com", "xn--mteri-kva.com")]
    [InlineData("a--b", "a--b")]
    [InlineData("ornek.com:0", "ornek.com")]                // ping portu kullanmaz; yalnızca rakam olması yeter
    [InlineData("ornek.com:99999999999", "ornek.com")]
    [InlineData("mailto:kullanici@ornek.com", "ornek.com")]
    [InlineData(@"http://ornek.com\@baska.com", "ornek.com")]
    [InlineData("http://ornek.com@baska.com", "baska.com")]
    [InlineData("::", "::")]
    [InlineData("FE80::ABCD", "FE80::ABCD")]
    [InlineData("[::1]/64:80", "::1")]                      // '/' sonrası yoldur
    public void Host_MoreAcceptedForms(string text, string expected) => Assert.Equal(expected, NetQuery.Host(text));

    [Theory]
    [InlineData("1.2.3.256")]
    [InlineData("1.2.3.")]
    [InlineData("1.2.3.04")]
    [InlineData("0x7f.1")]
    [InlineData("-")]
    [InlineData("--")]
    [InlineData(":")]
    [InlineData(":80")]
    [InlineData("@")]
    [InlineData("ornek.com@")]
    [InlineData(@"C:\Users\ali")]
    [InlineData(@"\\")]
    [InlineData(@"\\\\sunucu")]
    [InlineData("http:/ornek.com")]
    [InlineData("http://http://ornek.com")]
    [InlineData("http://:80")]
    [InlineData("http://ornek.com:80:90")]
    [InlineData("FİLE://sunucu")]
    [InlineData("ornek.com:٨٠")]
    [InlineData("ornek.com:８０")]
    [InlineData("ornek.com:-80")]
    [InlineData("ornek.com:80\0")]
    [InlineData("a%20b")]
    [InlineData("ornek,com")]
    [InlineData("a|b")]
    [InlineData("a&b")]
    [InlineData("\"a\"")]
    [InlineData("$(a)")]
    [InlineData("`a`")]
    [InlineData("<a>")]
    [InlineData("a;b")]
    [InlineData("[::1]:")]
    [InlineData(":::")]
    [InlineData("1:2:3:4:5:6:7:8:9")]
    [InlineData("::ffff:192.168.1.300")]
    [InlineData("::fffff")]
    public void Host_MoreRejectedForms(string text) => Assert.Null(NetQuery.Host(text));

    public static TheoryData<string> HugeInputs() =>
    [
        new string('a', 10_000),
        new string('1', 10_000),
        new string('.', 10_000),
        new string(':', 10_000),
        new string('[', 10_000),
        new string(']', 10_000),
        new string('@', 10_000),
        new string('/', 10_000),
        new string('-', 10_000),
        new string('%', 10_000),
        new string('\\', 10_000),
        "http://" + new string('a', 10_000),
        string.Concat(Enumerable.Repeat("a.", 5_000)) + "a",
        "1.2.3." + new string('9', 240),
        new string('9', 250),
        "[" + new string(':', 10_000) + "]:80",
        "h " + new string(',', 10_000),
        "h " + new string('-', 10_000),
        "h " + string.Join(' ', Enumerable.Repeat("1-65535", 1_500)),
        "h " + string.Join(',', Enumerable.Repeat("80-", 3_000)),
        new string(' ', 10_000),
        new string(',', 10_000),
        new string('\0', 10_000),
        string.Concat(Enumerable.Repeat("😀", 5_000)),
        string.Concat(Enumerable.Repeat("://", 3_000)),
        string.Concat(Enumerable.Repeat("a:1 ", 2_500)),
    ];

    [Theory]
    [MemberData(nameof(HugeInputs))]
    public void HugeGarbage_IsRejected_WithoutThrowing(string text)
    {
        Assert.Null(NetQuery.Host(text));
        Assert.Null(NetQuery.Ports(text));
    }

    [Fact]
    public void Ports_HugeButValidList_IsRead()
    {
        Assert.Null(NetQuery.Ports("h:" + new string('9', 10_000)));
        AssertPorts("h", [80], NetQuery.Ports("h " + string.Join(',', Enumerable.Repeat("80", 5_000))));
        AssertPorts("h", Enumerable.Range(1, 64), NetQuery.Ports("h " + string.Join(',', Enumerable.Range(1, 64).Reverse())));
        Assert.Null(NetQuery.Ports("h " + string.Join(',', Enumerable.Range(1, 65))));
    }

    [Theory]
    [InlineData("h 65530-65535", new[] { 65530, 65531, 65532, 65533, 65534, 65535 })]
    [InlineData("h:00000000000000000000000080", new[] { 80 })]
    [InlineData("h 443 80", new[] { 80, 443 })]
    [InlineData("h 22 22 22", new[] { 22 })]
    [InlineData("h:80/yol", new[] { 80 })]
    [InlineData("h/yol 80", new[] { 80 })]
    [InlineData("h 80\r\n443", new[] { 80, 443 })]
    public void Ports_BoundariesAndOrder(string text, int[] ports) => AssertPorts("h", ports, NetQuery.Ports(text));

    [Theory]
    [InlineData("h 65535-65536")]
    [InlineData("h 0-5")]
    [InlineData("h:2147483648")]
    [InlineData("h:4294967376")]        // 32 bit taşınca 80 olurdu
    [InlineData("h:-2147483648")]
    [InlineData("h 80--82")]
    [InlineData("h 80–82")]             // kısa çizgi, tire değil
    [InlineData("h ８０")]
    [InlineData("h 1e2")]
    [InlineData("h 0x50")]
    [InlineData("h --")]
    [InlineData("h,80")]
    [InlineData("h:80 :443")]
    [InlineData("h 80:443")]
    [InlineData("http://x:")]
    [InlineData("http://x:0")]
    [InlineData("http://x:65536")]
    [InlineData("[::1]:0")]
    [InlineData("[::1]:")]
    [InlineData(@"C:\Users\ali")]
    [InlineData("https://ornek.com/a b")]
    public void Ports_MoreMalformedInput(string text) => Assert.Null(NetQuery.Ports(text));

    [Theory]
    [InlineData("h 80\0")]
    [InlineData("h:80\0")]
    [InlineData("h 80-82\0")]
    [InlineData("h \080")]
    public void Ports_RejectsNulInsideAPort(string text) => Assert.Null(NetQuery.Ports(text));

    [Theory]
    [InlineData("h ,")]
    [InlineData("h , ,")]
    [InlineData("h ,,,")]
    [InlineData("https://ornek.com ,")]
    public void Ports_SeparatorsWithoutAnyPort_AreNotAPortList(string text) => Assert.Null(NetQuery.Ports(text));

    [Theory]
    [InlineData("https://ornek.com:8443 443", "ornek.com", new[] { 443, 8443 })]
    [InlineData("a@b:22 80", "b", new[] { 22, 80 })]
    [InlineData(@"\\sunucu 445", "sunucu", new[] { 445 })]
    [InlineData("[fe80::1%12]:80", "fe80::1%12", new[] { 80 })]
    [InlineData("http://[::1]:8080", "::1", new[] { 8080 })]
    [InlineData("[::1]:80-82", "::1", new[] { 80, 81, 82 })]
    public void Ports_MoreForms(string text, string host, int[] ports) => AssertPorts(host, ports, NetQuery.Ports(text));

    [Fact]
    public void Ports_BareIPv6_NeverGivesUpItsLastGroupAsAPort()
    {
        var query = NetQuery.Ports("fe80::1:80");
        Assert.NotNull(query);
        Assert.Equal("fe80::1:80", query.Host);
        Assert.Same(NetQuery.CommonPorts, query.Ports);
    }

    [Fact]
    public void PortLists_CannotBeChangedByTheCaller()
    {
        Assert.Throws<NotSupportedException>(() => ((IList<int>)NetQuery.CommonPorts)[0] = 1);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)NetQuery.Ports("h:80,443")!.Ports).Add(1));
        Assert.Throws<NotSupportedException>(() => ((IList<int>)NetQuery.Ports("http://h")!.Ports)[0] = 1);
        Assert.Equal(14, NetQuery.CommonPorts.Count);
        Assert.Equal(NetQuery.CommonPorts.Order(), NetQuery.CommonPorts);
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    [InlineData("ar-SA")]
    [InlineData("sv-SE")]
    [InlineData("")]
    public void Queries_DoNotDependOnCulture(string culture) => UnderCulture(culture, () =>
    {
        Assert.Equal("İSTANBUL-PC", NetQuery.Host("HTTPS://İSTANBUL-PC:443/"));
        Assert.Equal("TITIZ.ınfo", NetQuery.Host("TITIZ.ınfo"));
        AssertPorts("IŞIK", [80], NetQuery.Ports("HTTP://IŞIK"));
        AssertPorts("ışık", [443], NetQuery.Ports("HTTPS://ışık"));
        AssertPorts("x", [21], NetQuery.Ports("FTP://x"));
        AssertPorts("x", [22], NetQuery.Ports("SSH://x"));
        AssertPorts("h", [1234, 65535], NetQuery.Ports("h:65535,1234"));
        Assert.Null(NetQuery.Ports("h:1.234"));
        Assert.Null(NetQuery.Ports("h 1 234,5.6"));
    });

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    [InlineData("ar-SA")]
    [InlineData("sv-SE")]
    [InlineData("")]
    public void Reports_DoNotDependOnCulture(string culture) => UnderCulture(culture, () =>
    {
        Assert.Equal(
            "a\n3 gönderildi, 2 alındı, %33 kayıp\nen az 1234567 ms · ortalama 1234568 ms · en çok 1234568 ms",
            NetReport.Ping("a", null, [1234567, null, 1234568]));
        Assert.Equal("ISTANBUL\n1 gönderildi, 1 alındı, %0 kayıp\nen az 1 ms · ortalama 1 ms · en çok 1 ms", NetReport.Ping("ISTANBUL", "istanbul", [1]));
        Assert.Equal("65535: açık · 12345 ms", NetReport.Port(65535, true, 12345));
        Assert.Equal(" 1  10.0.0.1  12345 ms", NetReport.Hop(1, "10.0.0.1", 12345));
        Assert.Equal("255.255.128.0", NetReport.Mask(17));
        Assert.Equal(
            "Ethernet\n  IP: 10.0.0.1/24 (255.255.255.0)\n  Ağ geçidi: 10.0.0.254\n  DNS: 1.1.1.1\n  MAC: 00-11-22-33-44-55",
            NetReport.Adapter(new AdapterInfo("Ethernet", "10.0.0.1", 24, "10.0.0.254", ["1.1.1.1"], "00-11-22-33-44-55")));
    });

    [Fact]
    public void Mask_EveryPrefix_IsThatManyLeadingOnes()
    {
        for (var prefix = 0; prefix <= 32; prefix++)
        {
            var bits = string.Concat(NetReport.Mask(prefix).Split('.').Select(part => Convert.ToString(int.Parse(part, CultureInfo.InvariantCulture), 2).PadLeft(8, '0')));
            Assert.Equal(new string('1', prefix) + new string('0', 32 - prefix), bits);
        }
        Assert.Equal("", NetReport.Mask(int.MinValue));
        Assert.Equal("", NetReport.Mask(int.MaxValue));
    }

    [Fact]
    public void Ping_ExtremeTimes_DoNotThrow()
    {
        Assert.Equal(
            $"a\n2 gönderildi, 2 alındı, %0 kayıp\nen az {long.MaxValue} ms · ortalama {long.MaxValue} ms · en çok {long.MaxValue} ms",
            NetReport.Ping("a", null, [long.MaxValue, long.MaxValue]));
        Assert.Equal("a\n2 gönderildi, 2 alındı, %0 kayıp\nen az <1 ms · ortalama <1 ms · en çok <1 ms", NetReport.Ping("a", null, [-5, -1]));
    }

    [Fact]
    public void Ping_LongRun_KeepsExactCountsBesideRoundedLoss()
    {
        long?[] oneLost = [.. Enumerable.Range(0, 1000).Select(i => i == 0 ? (long?)null : 3)];
        long?[] oneBack = [.. Enumerable.Range(0, 1000).Select(i => i == 0 ? (long?)3 : null)];
        Assert.Equal("a\n1000 gönderildi, 999 alındı, %0 kayıp\nen az 3 ms · ortalama 3 ms · en çok 3 ms", NetReport.Ping("a", null, oneLost));
        Assert.Equal("a\n1000 gönderildi, 1 alındı, %100 kayıp\nen az 3 ms · ortalama 3 ms · en çok 3 ms", NetReport.Ping("a", null, oneBack));
    }

    [Fact]
    public void Ping_SingleEcho()
    {
        Assert.Equal("a\n1 gönderildi, 0 alındı, %100 kayıp\nYanıt yok", NetReport.Ping("a", null, [null]));
        Assert.Equal("a\n1 gönderildi, 1 alındı, %0 kayıp\nen az <1 ms · ortalama <1 ms · en çok <1 ms", NetReport.Ping("a", null, [0]));
        // 0 ve 1 ms'nin ortalaması 0,5 → 1 ms; "<1 ms" yalnızca yuvarlanmış değer 0 ise yazılır.
        Assert.Equal("a\n2 gönderildi, 2 alındı, %0 kayıp\nen az <1 ms · ortalama 1 ms · en çok 1 ms", NetReport.Ping("a", null, [0, 1]));
        Assert.Equal("a\n3 gönderildi, 3 alındı, %0 kayıp\nen az <1 ms · ortalama <1 ms · en çok 1 ms", NetReport.Ping("a", null, [0, 0, 1]));
    }

    [Fact]
    public void Hop_WideTtlAndOddTimes()
    {
        Assert.Equal("100  1.1.1.1  2 ms", NetReport.Hop(100, "1.1.1.1", 2));
        Assert.Equal(" 0  1.1.1.1  <1 ms", NetReport.Hop(0, "1.1.1.1", -3));
        Assert.Equal("30  2001:db8::1  7 ms", NetReport.Hop(30, "2001:db8::1", 7));
        Assert.Equal("100  *  zaman aşımı", NetReport.Hop(100, null, null));
    }

    [Fact]
    public void Port_NeverLeavesADoubleSpace()
    {
        foreach (var port in NetQuery.CommonPorts.Append(1).Append(65535))
        {
            var name = NetQuery.PortName(port);
            var label = name.Length == 0 ? $"{port}" : $"{port} {name}";
            Assert.Equal($"{label}: kapalı", NetReport.Port(port, false, 5));
            Assert.Equal($"{label}: açık · 5 ms", NetReport.Port(port, true, 5));
        }
        Assert.Equal("8080 HTTP (8080): açık · 1 ms", NetReport.Port(8080, true, 1));
    }

    [Fact]
    public void Dns_KeepsGivenOrderAndDuplicates() =>
        Assert.Equal(
            "h\n  10.0.0.2\n  10.0.0.1\n  10.0.0.2\nAdlar:\n  z.ornek.com\n  a.ornek.com",
            NetReport.Dns("h", ["10.0.0.2", "10.0.0.1", "10.0.0.2"], ["z.ornek.com", "a.ornek.com"]));

    [Fact]
    public void Adapter_PrefixEdgesAndOrder()
    {
        Assert.Equal("VPN\n  IP: 10.8.0.2/32 (255.255.255.255)", NetReport.Adapter(new AdapterInfo("VPN", "10.8.0.2", 32, null, [], null)));
        Assert.Equal("VPN\n  IP: 0.0.0.0/0 (0.0.0.0)", NetReport.Adapter(new AdapterInfo("VPN", "0.0.0.0", 0, null, [], null)));
        Assert.Equal("VPN\n  IP: 10.8.0.2/-1", NetReport.Adapter(new AdapterInfo("VPN", "10.8.0.2", -1, null, [], null)));
        Assert.Equal(
            "Wi-Fi\n  DNS: 8.8.8.8, 1.1.1.1, 2001:4860:4860::8888",
            NetReport.Adapter(new AdapterInfo("Wi-Fi", " ", 0, null, ["8.8.8.8", "1.1.1.1", "2001:4860:4860::8888"], null)));
        Assert.Equal("Yalnız ad", NetReport.Adapter(new AdapterInfo("Yalnız ad", "", 0, null, [], null)));
    }

    [Fact]
    public void Reports_UseLineFeedOnly_AndNoTrailingNewline()
    {
        string[] reports =
        [
            NetReport.Ping("a", "1.1.1.1", [1, null]),
            NetReport.Ping("a", "1.1.1.1", [null]),
            NetReport.Ping("a", null, []),
            NetReport.Port(80, true, 1),
            NetReport.Hop(1, null, null),
            NetReport.Dns("a", ["1.1.1.1"], ["b"]),
            NetReport.Dns("a", [], []),
            NetReport.Adapter(new AdapterInfo("E", "1.1.1.1", 24, "1.1.1.254", ["1.1.1.1"], "AA")),
        ];
        Assert.All(reports, report =>
        {
            Assert.DoesNotContain('\r', report);
            Assert.False(report.EndsWith('\n'));
            Assert.All(report.Split('\n'), line => Assert.Equal(line.TrimEnd(), line));
        });
    }

    private static void UnderCulture(string name, Action test)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
        try { test(); }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    private static void AssertPorts(string host, IEnumerable<int> ports, PortQuery? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(host, actual.Host);
        Assert.Equal(ports, actual.Ports);
    }

    /// <summary>İzleme ve ağ araçları aynı ad kuralını kullanır; birinin kabul ettiğini öteki reddetmesin.</summary>
    [Theory]
    [InlineData("sunucu.sirket.local.", true)]
    [InlineData("mu\u0308nchen.de", true)]        // ayrışık yazılmış ü
    [InlineData("sunucu", true)]
    [InlineData("fe80::1%12", true)]
    [InlineData("1.2.3.4.", false)]
    [InlineData("sunucu..", false)]
    [InlineData(".", false)]
    [InlineData("192.168.1.256", false)]
    [InlineData("-sunucu", false)]
    [InlineData("fe80::1%;calc", false)]
    public void HostRules_AreTheSameForMonitoringAndTools(string host, bool valid)
    {
        Assert.Equal(valid ? host : null, NetQuery.Host(host));
        Assert.Equal(valid, YuzerAda.Core.Monitoring.EndpointParser.TryParse(host, out _));
    }

    [Fact]
    public void HostRules_LimitTheLengthEverywhere()
    {
        var tooLong = string.Join('.', Enumerable.Repeat("abcdefghi", 26));
        Assert.Null(NetQuery.Host(tooLong));
        Assert.False(YuzerAda.Core.Monitoring.EndpointParser.TryParse(tooLong, out _));
    }

    [Theory]
    [InlineData("sunucu 1-1024", "En çok 64 port sınanabilir.")]
    [InlineData("sunucu:1-65", "En çok 64 port sınanabilir.")]
    [InlineData("sunucu:abc", "Portlar anlaşılamadı. Örnek: sunucu:80,443")]
    [InlineData("sunucu 0", "Portlar anlaşılamadı. Örnek: sunucu:80,443")]
    [InlineData("sunucu 90-80", "Portlar anlaşılamadı. Örnek: sunucu:80,443")]
    [InlineData("-sunucu 80", "Adres anlaşılamadı.")]
    [InlineData("", "Adres anlaşılamadı.")]
    [InlineData("sunucu:80,443", "")]
    [InlineData("sunucu 1-64", "")]
    public void PortsError_SaysWhichPartIsWrong(string text, string expected)
    {
        Assert.Equal(expected, NetQuery.PortsError(text));
        Assert.Equal(expected.Length == 0, NetQuery.Ports(text) is not null);
    }
}
