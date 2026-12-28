using YuzerAda.Core.Mail;
using YuzerAda.Core.Notifications;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Sound;

namespace YuzerAda.Core.Tests;

public class MailAndMelodyTests
{
    private static readonly DateTime T = new(2026, 12, 28, 9, 0, 0);

    private static InboxMail Mail(string id, int minutes, bool unread = true) => new(id, "Ayşe", "Konu " + id, T.AddMinutes(minutes), unread);

    [Fact]
    public void Feed_FirstReadIsBaseline_ThenOnlyNewUnread_OldestFirst()
    {
        var feed = new MailFeed();
        Assert.Empty(feed.TakeNew("kutu", [Mail("b", 2), Mail("a", 1)]));
        Assert.Equal(["c", "d"], feed.TakeNew("kutu", [Mail("d", 4), Mail("c", 3), Mail("b", 2)]).Select(m => m.Id));
        Assert.Empty(feed.TakeNew("kutu", [Mail("d", 4), Mail("c", 3)]));
        Assert.Empty(feed.TakeNew("kutu", [Mail("e", 5, unread: false)]));
    }

    [Fact]
    public void Feed_OldMailEnteringTheList_IsNotNew()
    {
        // Üstteki posta silinince listeye daha eskiler girer.
        var feed = new MailFeed();
        feed.TakeNew("kutu", [Mail("b", 2)]);
        Assert.Empty(feed.TakeNew("kutu", [Mail("eski", 1)]));
    }

    [Fact]
    public void Feed_AccountsAreSeparate_EmptyInboxWorks()
    {
        var feed = new MailFeed();
        feed.TakeNew("dolu", [Mail("a", 10)]);
        Assert.Empty(feed.TakeNew("boş", []));
        Assert.Equal("x", Assert.Single(feed.TakeNew("boş", [Mail("x", 5)])).Id);
    }

    [Theory]
    [InlineData("Outlook", true)]
    [InlineData("Mail and Calendar", true)]
    [InlineData("E-Posta", true)]
    [InlineData("Mozilla Thunderbird", true)]
    [InlineData("WhatsApp", false)]
    public void IsMail(string app, bool expected) => Assert.Equal(expected, MailRules.IsMail(app));

    [Fact]
    public void IsSame_MatchesSubjectInsideToast()
    {
        Assert.True(MailRules.IsSame(["Ayşe", "Fatura  Aralık", "Merhaba"], "Fatura Aralık"));
        Assert.True(MailRules.IsSame(["Ayşe", "Fatura Aralık ayrıntılar ektedir"], "Fatura Aralık"));
        Assert.False(MailRules.IsSame(["Ayşe", "Toplantı"], "Fatura Aralık"));
        Assert.False(MailRules.IsSame(["Ayşe", "Toplantı"], ""));
    }

    [Theory]
    [InlineData(OutlookState.Connected, "doğrudan bağlı")]
    [InlineData(OutlookState.Failed, "yönetici")]
    [InlineData(OutlookState.NewOutlook, "Yeni Outlook")]
    public void Diagnosis_ExplainsOutlook(OutlookState state, string expected) =>
        Assert.Contains(expected, NotificationDiagnosis.ExplainOutlook(state));

    [Fact]
    public void Diagnosis_NoOutlook_SaysNothing() => Assert.Equal("", NotificationDiagnosis.ExplainOutlook(OutlookState.NotRunning));

    [Fact]
    public void Melody_IsValidWav_Audible_WithoutClipping_EndsQuietly()
    {
        var wav = Melody.CreateWav();
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));

        var samples = Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => (int)BitConverter.ToInt16(wav, 44 + i * 2)).ToArray();
        Assert.InRange(samples.Length / (double)Melody.SampleRate, 0.5, 1.5);
        Assert.InRange(samples.Max(Math.Abs), 16_000, 30_000);
        Assert.True(Math.Abs(samples[0]) < 200);
        Assert.True(samples[^400..].Max(Math.Abs) < 200);
    }

    [Fact]
    public void Apps_AddOnce_NameFromFile()
    {
        List<AppShortcut> apps = [];
        Assert.True(AppShortcut.Add(apps, "", @"C:\Program Files\Not Defteri.lnk"));
        Assert.False(AppShortcut.Add(apps, "Başka", @"c:\program files\not defteri.LNK"));
        Assert.True(AppShortcut.Add(apps, "Hesap Makinesi", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"));
        Assert.Equal(["Not Defteri", "Hesap Makinesi"], apps.Select(a => a.Name));
    }
}
