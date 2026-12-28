using System.Windows.Threading;
using YuzerAda.Core.Calendar;
using YuzerAda.Core.Mail;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>Outlook'tan okunan randevuları tutar ve zamanı gelince hatırlatır.</summary>
public sealed class CalendarWatch : IDisposable
{
    private readonly NotificationSettings _settings;
    private readonly OutlookService _outlook;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly MeetingReminder _reminder = new();
    private int _minute = -1;
    private DateTime? _hiddenSince;

    public CalendarWatch(NotificationSettings settings, OutlookService outlook)
    {
        (_settings, _outlook) = (settings, outlook);
        outlook.CalendarRead += meetings =>
        {
            Meetings = meetings;
            Check(changed: true);
        };
        _timer.Tick += (_, _) => Check(changed: false);
        _timer.Start();
    }

    /// <summary>Outlook kapanınca son okunanlar kalır; henüz okunmadıysa null.</summary>
    public IReadOnlyList<Meeting>? Meetings { get; private set; }

    public OutlookState Outlook => _outlook.State;

    /// <summary>Dar adadaki geri sayım; hatırlatılacak randevu yoksa boş.</summary>
    public string Badge => Agenda.Badge(Meetings ?? [], DateTime.Now, _settings.MeetingLead);

    /// <summary>Randevular veya "12 dk sonra" gibi yazılar değişti.</summary>
    public event Action? Changed;

    public event Action<Meeting, string, string>? Reminder;

    /// <summary>Ada tam ekran yüzünden gizliyken true döner; hatırlatmalar o zaman bekletilir.</summary>
    public Func<bool>? IsIslandHidden { get; set; }

    public void Dispose() => _timer.Stop();

    private void Check(bool changed)
    {
        var now = DateTime.Now;
        if (IsIslandHidden?.Invoke() == true)
        {
            _hiddenSince ??= now;
        }
        else
        {
            foreach (var (meeting, title, text) in _reminder.Due(Meetings ?? [], now, _settings.MeetingLead, _hiddenSince)) Reminder?.Invoke(meeting, title, text);
            _hiddenSince = null;
        }
        if (!changed && now.Minute == _minute) return;
        _minute = now.Minute;
        Changed?.Invoke();
    }
}
