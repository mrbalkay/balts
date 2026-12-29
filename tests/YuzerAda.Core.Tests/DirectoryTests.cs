using YuzerAda.Core.Domain;

namespace YuzerAda.Core.Tests;

public class DirectoryTests
{
    [Fact]
    public void Filter_EscapesWhatTheUserTyped()
    {
        Assert.Equal(@"(&(objectCategory=person)(objectClass=user)(anr=a\2a\28b\29\5c\00))", AdQuery.Find(" a*(b)\\\0 "));
        Assert.Contains("lockoutTime>=1", AdQuery.Locked);
    }

    [Fact]
    public void Filter_FindsByMailAndBySignInName()
    {
        // anr bu alanlara bakmaz ya da yalnızca başını tutar.
        Assert.Contains("(userPrincipalName=ayse@firma.com)", AdQuery.Find("ayse@firma.com"));
        Assert.Equal(AdQuery.Find("ayse"), AdQuery.Find(@"FIRMA\ayse"));
    }

    [Theory]
    [InlineData(0x10, 0, AdState.Locked)]
    [InlineData(0x2, 0, AdState.Disabled)]
    [InlineData(0x12, 0, AdState.Locked)]
    [InlineData(0x800000, 0, AdState.PasswordExpired)]
    [InlineData(0x200, 0, AdState.Normal)]
    [InlineData(0x200, 100, AdState.Expired)]
    [InlineData(0x200, long.MaxValue, AdState.Normal)]
    public void State_ComesFromTheFlags(int flags, long expires, AdState state) =>
        Assert.Equal(state, AdUser.StateOf(flags, expires, new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void Dates_NeverAndMissing_AreNull()
    {
        Assert.Null(AdUser.Date(0));
        Assert.Null(AdUser.Date(long.MaxValue));
        Assert.Null(AdUser.Date(-1));
        Assert.Equal(2026, AdUser.Date(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero).ToFileTime())!.Value.Year);
    }

    [Theory]
    [InlineData(0x80070005, "yetkin yok")]
    [InlineData(0x80072035, "ilke")] // Sunucu isteği yerine getirmedi: parola ilkesi.
    [InlineData(0x800708C5, "ilke")]
    [InlineData(0x8007203A, "ulaşılamadı")]
    [InlineData(0x8007054B, "etki alanı")]
    [InlineData(0x8007054B, "VPN")] // Ağın dışındaki dizüstü de bu kodu alır.
    [InlineData(0x80072020, "etki alanı")]
    [InlineData(0x80072030, "bulunamadı")]
    public void Error_SaysWhatToDo(uint code, string part) => Assert.Contains(part, AdText.Error(unchecked((int)code), "ham"));

    [Fact]
    public void PasswordThatNeverExpires_IsNotForcedToChange()
    {
        var user = new AdUser("", "servis", "Servis", AdState.Normal, NeverExpires: AdUser.PasswordNeverExpires(0x10200));
        Assert.True(user.NeverExpires);
        Assert.Contains("Parola: süresi dolmaz", AdText.Details(user));
        Assert.Contains("Parola: ilk oturumda değiştirilecek", AdText.Details(user with { NeverExpires = false }));
        Assert.EndsWith("süresi dolmaz", AdText.Details(user with { PasswordSet = DateTimeOffset.Now }).First());
    }

    [Fact]
    public void UnknownError_KeepsWindowsText() => Assert.Contains("ham ileti", AdText.Error(1, "ham ileti\r\n"));
}
