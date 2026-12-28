using YuzerAda.Core.Calendar;

namespace YuzerAda.Core.Tests;

public class CalendarTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 14, 0, 0);

    private static Meeting At(double minutes, double length = 30, string subject = "Bütçe", string place = "", bool allDay = false) =>
        new(subject + minutes, subject, Now.AddMinutes(minutes), Now.AddMinutes(minutes + length), place, allDay, false);

    [Fact]
    public void Upcoming_SkipsEnded_AndSortsByStart()
    {
        var agenda = Agenda.Upcoming([At(60), At(-60), At(-10), At(5)], Now);
        Assert.Equal([-10, 5, 60], agenda.Select(m => (m.Start - Now).TotalMinutes));
    }

    [Fact]
    public void Upcoming_DropsDuplicatesFromSharedCalendars() => Assert.Single(Agenda.Upcoming([At(5), At(5) with { Id = "başka" }], Now));

    [Fact]
    public void Next_IgnoresAllDayAndRunning() =>
        Assert.Equal(20, (Agenda.Next([At(-600, 1440, allDay: true), At(-10), At(20)], Now)!.Start - Now).TotalMinutes);

    [Theory]
    [InlineData(-5, "sürüyor · 25 dk kaldı")]
    [InlineData(0.5, "şimdi")]
    [InlineData(12, "12 dk sonra")]
    [InlineData(59.5, "1 sa sonra")]
    [InlineData(150, "2 sa 30 dk sonra")]
    public void When_IsRelativeToday(double minutes, string expected) => Assert.Equal(expected, Agenda.When(At(minutes), Now));

    [Fact]
    public void When_NamesOtherDays()
    {
        Assert.Equal("yarın 09:00", Agenda.When(At(19 * 60), Now));
        Assert.Equal("30 Aralık Çarşamba 14:00", Agenda.When(At(48 * 60), Now));
        Assert.Equal("tüm gün", Agenda.When(At(-840, 1440, allDay: true), Now));
    }

    [Fact]
    public void Reminder_BeforeAndAtStart_OnceEach()
    {
        var reminder = new MeetingReminder();
        var meeting = At(12, place: "Oda 2");
        Assert.Empty(reminder.Due([meeting], Now, 10));
        Assert.Equal(("Bütçe", "10 dk sonra · 14:12 · Oda 2"), Text(reminder.Due([meeting], Now.AddMinutes(2), 10)));
        Assert.Empty(reminder.Due([meeting], Now.AddMinutes(3), 10));
        Assert.Equal(("Bütçe", "şimdi başlıyor · 14:12 · Oda 2"), Text(reminder.Due([meeting], Now.AddMinutes(12), 10)));
        Assert.Empty(reminder.Due([meeting], Now.AddMinutes(12.5), 10));
        Assert.Empty(reminder.Due([meeting], Now.AddMinutes(20), 10));

        static (string, string) Text(IReadOnlyList<(Meeting Meeting, string Title, string Text)> due) => (due.Single().Title, due.Single().Text);
    }

    [Fact]
    public void Reminder_Off_AllDay_AndLateStart_AreSilent()
    {
        Assert.Empty(new MeetingReminder().Due([At(5)], Now, 0));
        Assert.Empty(new MeetingReminder().Due([At(5, allDay: true)], Now, 10));
        Assert.Empty(new MeetingReminder().Due([At(-3)], Now, 10)); // uygulama toplantının ortasında açıldı
    }

    [Fact]
    public void Reminder_ZeroLengthMeeting_IsAlsoToldAtItsStart()
    {
        var reminder = new MeetingReminder();
        var meeting = At(0, 0);
        Assert.StartsWith("şimdi başlıyor", Assert.Single(reminder.Due([meeting], Now.AddSeconds(5), 10)).Text);
        Assert.Empty(reminder.Due([meeting], Now.AddSeconds(15), 10));
        Assert.Empty(new MeetingReminder().Due([meeting], Now.AddMinutes(2), 10));
    }

    [Fact]
    public void Reminder_AfterFullScreen_TellsWhatStartedMeanwhile()
    {
        var hidden = Now.AddMinutes(-20);
        Assert.StartsWith("6 dk önce başladı", Assert.Single(new MeetingReminder().Due([At(-6)], Now, 10, hidden)).Text);
        Assert.Empty(new MeetingReminder().Due([At(-30, 60)], Now, 10, hidden)); // gizlenmeden önce başlamış
        Assert.Empty(new MeetingReminder().Due([At(-19, 10)], Now, 10, hidden)); // bitmiş
    }

    [Fact]
    public void Reminder_FollowsAMovedMeeting()
    {
        var reminder = new MeetingReminder();
        var meeting = At(5);
        Assert.Single(reminder.Due([meeting], Now, 10));
        Assert.Single(reminder.Due([meeting with { Start = Now.AddMinutes(40), End = Now.AddMinutes(70) }], Now.AddMinutes(32), 10));
    }

    [Fact]
    public void UntitledMeeting_HasAName() => Assert.Equal("(Konusuz)", new MeetingReminder().Due([At(5, subject: " ")], Now, 10).Single().Title);

    [Fact]
    public void Days_AreGroupedForTheWidget()
    {
        var days = Agenda.Days([At(10), At(20), At(20 * 60)], Now);
        Assert.Equal(["Bugün", "Yarın"], days.Select(d => d.Name));
        Assert.Equal([2, 1], days.Select(d => d.Meetings.Count));
    }

    [Fact]
    public void Days_MeetingThatStartedYesterday_IsUnderToday() =>
        Assert.Equal("Bugün", Agenda.Days([At(-24 * 60, 25 * 60)], Now).Single().Name);

    [Theory]
    [InlineData(10, 10, "10 dk")]
    [InlineData(0.4, 10, "1 dk")]
    [InlineData(11, 10, "")]
    [InlineData(5, 0, "")]
    public void Badge_CountsDownBeforeTheMeeting(double minutes, int lead, string expected) => Assert.Equal(expected, Agenda.Badge([At(minutes)], Now, lead));
}
