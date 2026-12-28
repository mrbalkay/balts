using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Calendar;
using YuzerAda.Core.Mail;

namespace YuzerAda.App.Widgets;

/// <summary>Outlook takvimindeki bugünün ve gelecek günlerin randevuları.</summary>
public partial class AgendaWidget : UserControl
{
    private readonly CalendarWatch _calendar;

    public AgendaWidget(CalendarWatch calendar)
    {
        _calendar = calendar;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _calendar.Changed -= Render;
            _calendar.Changed += Render;
            Render();
        };
        Unloaded += (_, _) => _calendar.Changed -= Render;
    }

    private void Render()
    {
        var now = DateTime.Now;
        var meetings = _calendar.Meetings ?? [];
        var days = Agenda.Days(meetings, now);
        NextText.Text = Agenda.Next(meetings, now) is { } next ? $"  sıradaki {Agenda.When(next, now)}" : "";
        EmptyText.Text = days.Count > 0 ? "" : _calendar.Outlook switch
        {
            OutlookState.NewOutlook => "Yeni Outlook takvimini başka programlara açmıyor. Randevular klasik Outlook açıkken görünür.",
            _ when _calendar.Meetings is not null => "Gelecek yedi günde randevu yok.",
            OutlookState.Connected => "Takvim okunuyor…",
            _ => "Randevular klasik Outlook açıkken burada görünür.",
        };
        Rows.Children.Clear();
        foreach (var (name, items) in days)
        {
            var header = new TextBlock { Text = name, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, Rows.Children.Count == 0 ? 0 : 6, 0, 3) };
            header.SetResourceReference(TextBlock.ForegroundProperty, "AgendaBrush");
            Rows.Children.Add(header);
            foreach (var meeting in items) Rows.Children.Add(Row(meeting, now));
        }
    }

    private static Border Row(Meeting meeting, DateTime now)
    {
        var running = !meeting.AllDay && meeting.Start <= now;
        var time = new TextBlock { Text = meeting.AllDay ? "gün" : Agenda.Clock(meeting.Start), FontSize = 12, Width = 36, Margin = new Thickness(0, 0, 6, 0) };
        time.SetResourceReference(TextBlock.ForegroundProperty, running ? "AgendaBrush" : "MutedBrush");
        DockPanel.SetDock(time, Dock.Left);

        var bar = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 1, 7, 1), Opacity = running ? 1 : 0.45 };
        bar.SetResourceReference(Border.BackgroundProperty, "AgendaBrush");
        DockPanel.SetDock(bar, Dock.Left);

        var lines = new StackPanel { Children = { new TextBlock { Text = meeting.Title, TextTrimming = TextTrimming.CharacterEllipsis } } };
        if (!string.IsNullOrWhiteSpace(meeting.Location))
        {
            var place = new TextBlock { Text = meeting.Location.Trim(), FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
            place.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            lines.Children.Add(place);
        }

        var row = new Border
        {
            Background = System.Windows.Media.Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(2, 1, 6, 4), Child = new DockPanel { Children = { time, bar, lines } },
            ToolTip = $"{meeting.Title}\n{Agenda.When(meeting, now)}{(meeting.AllDay ? "" : $" · {Agenda.Clock(meeting.Start)}–{Agenda.Clock(meeting.End)}")}\nTıkla: Outlook'ta aç",
        };
        AutomationProperties.SetName(row, meeting.Title);
        // Basış da burada biter: yoksa widget sürüklenmeye başlar ve tıklama kaybolur.
        row.MouseLeftButtonDown += (_, e) => e.Handled = true;
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            OutlookService.Open(meeting);
        };
        return row;
    }
}
