using YuzerAda.Core.Todo;

namespace YuzerAda.Core.Tests;

public class TodoTests
{
    // 27 Aralık 2026 Pazar, 15:00
    private static readonly DateTime Now = new(2026, 12, 27, 15, 0, 0);

    [Theory]
    [InlineData("süt al", "süt al", null, false)]
    [InlineData("yarın 14:30 toplantı", "toplantı", "2026-12-28 14:30", true)]
    [InlineData("Toplantı yarın saat 9", "Toplantı", "2026-12-28 09:00", true)]
    [InlineData("saat 14.30'da ara", "ara", "2026-12-28 14:30", true)]
    [InlineData("18:00 spor", "spor", "2026-12-27 18:00", true)]
    [InlineData("09:00 ilaç", "ilaç", "2026-12-28 09:00", true)]
    [InlineData("çay 5 dk sonra", "çay", "2026-12-27 15:05", true)]
    [InlineData("2 saat sonra ara", "ara", "2026-12-27 17:00", true)]
    [InlineData("yarım saat sonra fırın", "fırın", "2026-12-27 15:30", true)]
    [InlineData("3 gün sonra kira", "kira", "2026-12-30 00:00", false)]
    [InlineData("Cuma günü rapor", "rapor", "2027-01-01 00:00", false)]
    [InlineData("pazar temizlik", "temizlik", "2027-01-03 00:00", false)]
    [InlineData("SALI 10:00 diş", "diş", "2026-12-29 10:00", true)]
    [InlineData("öbür gün kargo", "kargo", "2026-12-29 00:00", false)]
    [InlineData("5 ocak fatura", "fatura", "2027-01-05 00:00", false)]
    [InlineData("31 Aralık 23:59 yılbaşı", "yılbaşı", "2026-12-31 23:59", true)]
    [InlineData("bugün market", "market", "2026-12-27 00:00", false)]
    [InlineData("3.50 TL borç", "3.50 TL borç", null, false)]
    [InlineData("31 şubat deneme", "31 şubat deneme", null, false)]
    [InlineData("yarın", "yarın", "2026-12-28 00:00", false)]
    [InlineData("pazarlık yap", "pazarlık yap", null, false)]
    [InlineData("1 saat 30 dk sonra çay", "çay", "2026-12-27 16:30", true)]
    [InlineData("1 buçuk saat sonra çay", "çay", "2026-12-27 16:30", true)]
    [InlineData("3 gün sonra saat 14:00 doktor", "doktor", "2026-12-30 14:00", true)]
    [InlineData("akşam saat 8'de annemi ara", "annemi ara", "2026-12-27 20:00", true)]
    [InlineData("bu akşam 8 yemek", "yemek", "2026-12-27 20:00", true)]
    [InlineData("yarın akşam 8'de yemek", "yemek", "2026-12-28 20:00", true)]
    [InlineData("yarın öğleden sonra 3'te doktor", "doktor", "2026-12-28 15:00", true)]
    [InlineData("yarın sabah 9 koşu", "koşu", "2026-12-28 09:00", true)]
    [InlineData("bugün saat 5'te market", "market", "2026-12-27 17:00", true)]
    [InlineData("gece 12'de kapat", "kapat", "2026-12-28 00:00", true)]
    [InlineData("haftaya salı 10:00 diş", "diş", "2026-12-29 10:00", true)]
    [InlineData("haftaya rapor", "rapor", "2027-01-03 00:00", false)]
    [InlineData("5 ocak 2028 vize", "vize", "2028-01-05 00:00", false)]
    [InlineData("akşam yemeği hazırla", "akşam yemeği hazırla", null, false)]
    [InlineData("99999999999 gün sonra", "99999999999 gün sonra", null, false)]
    public void Parse_Turkish(string input, string text, string? due, bool hasTime)
    {
        var item = TodoParser.Parse(input, Now);
        Assert.Equal((text, due, hasTime), (item.Text, item.Due?.ToString("yyyy-MM-dd HH:mm"), item.HasTime));
    }

    [Fact]
    public void Parse_NextWeekday_SkipsThisWeek() => // 28 Aralık Pazartesi: "haftaya salı" ertesi gün değildir.
        Assert.Equal(new DateTime(2027, 1, 5), TodoParser.Parse("haftaya salı diş", Now.AddDays(1)).Due);

    [Fact]
    public void Due_ReturnsTimedOpenItems_UntilReminded()
    {
        TodoItem[] items =
        [
            new() { Text = "geçmiş", Due = Now.AddMinutes(-1), HasTime = true },
            new() { Text = "tam", Due = Now, HasTime = true },
            new() { Text = "gelecek", Due = Now.AddMinutes(1), HasTime = true },
            new() { Text = "saatsiz", Due = Now.Date },
            new() { Text = "bitti", Due = Now, HasTime = true, Done = true },
        ];
        Assert.Equal(["geçmiş", "tam"], TodoRules.Due(items, Now).Select(i => i.Text));
        items[0].Reminded = true;
        Assert.Equal(["tam"], TodoRules.Due(items, Now).Select(i => i.Text));
    }

    [Fact]
    public void Sort_OpenByDue_UndatedLater_DoneLast()
    {
        TodoItem[] items =
        [
            new() { Text = "bitti", Due = Now, Done = true }, new() { Text = "tarihsiz" },
            new() { Text = "yarın", Due = Now.AddDays(1) }, new() { Text = "bugün", Due = Now },
        ];
        Assert.Equal(["bugün", "yarın", "tarihsiz", "bitti"], TodoRules.Sort(items).Select(i => i.Text));
    }

    [Fact]
    public void Overdue_DateOnlyItem_WaitsUntilDayEnds()
    {
        var today = new TodoItem { Due = Now.Date };
        Assert.False(TodoRules.IsOverdue(today, Now));
        Assert.True(TodoRules.IsOverdue(today, Now.AddDays(1)));
        Assert.True(TodoRules.IsOverdue(new TodoItem { Due = Now.AddMinutes(-1), HasTime = true }, Now));
        Assert.False(TodoRules.IsOverdue(new TodoItem { Due = Now.Date.AddDays(-3), Done = true }, Now));
    }

    [Theory]
    [InlineData("2026-12-27 18:00", true, "bugün 18:00")]
    [InlineData("2026-12-28 00:00", false, "yarın")]
    [InlineData("2027-01-05 10:00", true, "5 Oca Sal 10:00")]
    public void DueText_IsShort(string due, bool hasTime, string expected) =>
        Assert.Equal(expected, TodoRules.DueText(new TodoItem { Due = DateTime.Parse(due), HasTime = hasTime }, Now));
}
