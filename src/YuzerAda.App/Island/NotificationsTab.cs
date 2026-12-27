using System.Windows;
using System.Windows.Controls;
using YuzerAda.App.Services;
using YuzerAda.Core.Notifications;

namespace YuzerAda.App.Island;

public sealed class NotificationsTab : ListTab
{
    private const int MaxRows = 30;
    private readonly IslandContext _ctx;
    private string _status = "";
    private bool _testing;

    public NotificationsTab(IslandContext ctx)
    {
        _ctx = ctx;
        ctx.Notifications.EntriesChanged += Invalidate;
        ctx.Notifications.Changed += () =>
        {
            if (!_testing) _status = ""; // İzin değişince eski sonuç yanıltır.
            Invalidate();
        };
    }

    public override void Refresh()
    {
        _ctx.Notifications.MarkRead();
        base.Refresh();
    }

    protected override void Build()
    {
        var service = _ctx.Notifications;
        var settings = _ctx.Settings.Notifications;
        var entries = service.Entries;
        Heading.Text = entries.Count == 0 ? "Bildirimler" : $"Bildirimler ({entries.Count})";

        if (!settings.Enabled)
        {
            Info.Text = "Bildirimler kapalı.";
            AddAction("Aç", () =>
            {
                settings.Enabled = true;
                _ctx.Save();
                Invalidate();
            });
            return;
        }

        if (!service.HasAccess) AddAction("İzin ver", NotificationService.OpenWindowsSettings);
        AddAction(_testing ? "Deneniyor…" : "Denetle", Test);
        if (entries.Count > 0) AddAction("Temizle", service.Clear);

        Info.Text = _status.Length > 0 ? _status
            : !service.HasAccess ? "E-posta ve mesajları burada görmek için Windows'un bildirim iznini aç."
            : entries.Count == 0 ? "Yeni bildirim yok. E-posta görünmüyorsa Denetle'ye bas." : "";

        foreach (var entry in entries.Take(MaxRows))
        {
            if (NotificationText.ToMessage(entry.App, entry.Lines, settings.SenderOnly) is not { } m) continue;
            var time = Text(entry.Time.Date == DateTime.Today ? entry.Time.ToString("HH:mm") : entry.Time.ToString("dd.MM"), 11, 0.6);
            time.Margin = new Thickness(8, 0, 4, 0);
            DockPanel.SetDock(time, Dock.Right);
            var lines = new StackPanel { Children = { Text($"{m.Title}  ·  {m.App}", 12, 1, bold: true) } };
            if (m.Text.Length > 0) lines.Children.Add(Text(m.Text, 12, 0.75));
            AddRow(new DockPanel { Children = { time, lines } },
                () =>
                {
                    if (AppLauncher.OpenApp(entry.AppId)) service.Remove(entry.Id);
                },
                () => service.Remove(entry.Id));
        }
    }

    private async void Test()
    {
        if (_testing) return;
        _testing = true;
        _status = "";
        Invalidate();
        _status = await _ctx.Notifications.TestAsync();
        _testing = false;
        Invalidate();
    }
}
