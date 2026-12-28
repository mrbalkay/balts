using YuzerAda.Core.Monitoring;

namespace YuzerAda.Core.Tests;

public class WebAddressTests
{
    private static string[] Candidates(string address) => [.. WebAddress.Candidates(address).Select(u => u.AbsoluteUri)];

    [Theory]
    [InlineData("https://site.com/panel?a=b", "https://site.com/panel?a=b")]
    [InlineData("http://10.0.0.5:8080", "http://10.0.0.5:8080/")]
    public void WebTarget_OpensAsWritten(string address, string expected) => Assert.Equal([expected], Candidates(address));

    [Fact]
    public void BareHost_TriesSecureFirst_ThenCommonConsolePorts() =>
        Assert.Equal(["https://yazici/", "http://yazici/", "https://yazici:8443/", "http://yazici:8080/", "https://yazici:8006/", "https://yazici:9090/", "https://yazici:10000/"],
            Candidates("yazici"));

    [Fact]
    public void WrittenPort_IsTriedBeforeTheCommonOnes() =>
        Assert.Equal(["https://sunucu:9000/", "http://sunucu:9000/", "https://sunucu/", "http://sunucu/"], Candidates("sunucu:9000").Take(4));

    [Theory]
    [InlineData("sunucu:443", "https://sunucu/")]
    [InlineData("sunucu:80", "http://sunucu/")]      // 80 yazan şifresiz sayfayı istiyordur
    [InlineData("sunucu:8080", "https://sunucu:8080/")]
    public void WrittenWebPort_ComesFirst_WithoutRepeats(string address, string first)
    {
        var all = Candidates(address);
        Assert.Equal(first, all[0]);
        Assert.Equal(all.Distinct(), all);
    }

    [Theory]
    [InlineData("dc01:3389")]
    [InlineData("dc01:445")]
    [InlineData("dc01:22")]
    [InlineData("dc01:1433")]
    public void PortOfAnotherService_IsNotSentWebRequests(string address)
    {
        Assert.Equal(Candidates("dc01"), Candidates(address));
    }

    [Fact]
    public void IPv6_IsBracketed() => Assert.Equal("https://[2001:db8::10]/", Candidates("2001:db8::10")[0]);

    [Theory]
    [InlineData("")]
    [InlineData("bozuk adres")]
    [InlineData("file://c:/windows")]
    [InlineData("fe80::1%12")]   // tarayıcılar bölge kimlikli adresi açmaz
    public void NothingToOpen(string address) => Assert.Empty(Candidates(address));
}
