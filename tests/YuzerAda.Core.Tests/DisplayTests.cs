using YuzerAda.Core.Display;

namespace YuzerAda.Core.Tests;

public class DisplayTests
{
    [Theory]
    [InlineData(300, "05:00")]
    [InlineData(299.2, "05:00")]
    [InlineData(59, "00:59")]
    [InlineData(0, "00:00")]
    [InlineData(3661, "1:01:01")]
    public void Countdown_RoundsUp(double seconds, string expected) =>
        Assert.Equal(expected, Format.Countdown(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(0, "0 KB/sn")]
    [InlineData(1536, "2 KB/sn")]
    [InlineData(1024 * 1024 * 2.5, "2,5 MB/sn")]
    [InlineData(-5, "0 KB/sn")]
    public void Speed_IsTurkish(double bytes, string expected) => Assert.Equal(expected, Format.Speed(bytes));

    [Fact]
    public void MonthGrid_StartsOnMonday()
    {
        // 1 Aralık 2026 Salı.
        var days = MonthGrid.For(new DateOnly(2026, 12, 27));
        Assert.Equal(42, days.Count);
        Assert.Null(days[0]);
        Assert.Equal(1, days[1]);
        Assert.Equal(31, days[31]);
        Assert.Null(days[32]);
    }

    [Fact]
    public void MonthGrid_LeapFebruaryStartingSunday()
    {
        // 1 Şubat 2032 Pazar.
        var days = MonthGrid.For(new DateOnly(2032, 2, 10));
        Assert.Equal(1, days[6]);
        Assert.Equal(29, days.Max());
    }
}
