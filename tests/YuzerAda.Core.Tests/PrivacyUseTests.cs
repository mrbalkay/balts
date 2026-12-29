using YuzerAda.Core.Privacy;

namespace YuzerAda.Core.Tests;

public class PrivacyUseTests
{
    [Theory]
    [InlineData(5, 0, true)]
    [InlineData(5, 9, false)]
    [InlineData(0, 0, false)] // İzin verilmiş ama hiç kullanılmamış.
    [InlineData(2, 0, false)] // Bilgisayar o sırada kapanmış; kayıt açık kalmış.
    public void InUse_WhenStartedAndNotStopped(long start, long stop, bool active) => Assert.Equal(active, PrivacyUse.IsActive(start, stop, boot: 3));

    [Theory]
    [InlineData("C:#Program Files#Zoom#bin#Zoom.exe", "Zoom")]
    [InlineData("C:#Users#a#AppData#Local#ms-teams.exe", "Teams")]
    [InlineData("C:#x#chrome.exe", "Chrome")]
    [InlineData("C:#x#msedge.exe", "Edge")]
    [InlineData("MSTeams_8wekyb3d8bbwe", "Teams")]
    [InlineData("Microsoft.WindowsCamera_8wekyb3d8bbwe", "Kamera")]
    [InlineData("Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe", "Ses Kaydedici")]
    [InlineData("Firma.Uygulama_abc", "Uygulama")]
    [InlineData("", "Bir uygulama")]
    public void Name_IsReadable(string key, string name) => Assert.Equal(name, PrivacyUse.Name(key));

    [Fact]
    public void Text_NamesTheUsers()
    {
        Assert.Equal("Şu an mikrofon ve kamera kullanılmıyor", PrivacyUse.Text([], []));
        Assert.Equal("Mikrofon: Zoom, Teams", PrivacyUse.Text(["Zoom", "Teams"], []));
        Assert.Equal("Mikrofon: Zoom · Kamera: Zoom", PrivacyUse.Text(["Zoom"], ["Zoom"]));
    }
}
