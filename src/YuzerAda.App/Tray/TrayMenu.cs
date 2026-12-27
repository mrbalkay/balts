using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using H.NotifyIcon;
using YuzerAda.App.Services;
using YuzerAda.App.Themes;
using YuzerAda.App.Widgets;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Tray;

public sealed class TrayMenu : IDisposable
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly WidgetManager _widgets;
    private readonly MonitorService _monitors;
    private readonly StartupService _startup = new();
    private readonly Action _monitorChosen;
    private readonly Icon _image;
    private readonly TaskbarIcon _icon;
    private readonly ContextMenu _menu = new();
    private readonly DispatcherTimer _retry = new() { Interval = TimeSpan.FromSeconds(5) };

    public TrayMenu(AppSettings settings, Action save, WidgetManager widgets, MonitorService monitors, Action monitorChosen)
    {
        (_settings, _save, _widgets, _monitors, _monitorChosen) = (settings, save, widgets, monitors, monitorChosen);
        using (var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico")).Stream)
            _image = new Icon(stream);
        Rebuild();
        _icon = new TaskbarIcon { ToolTipText = "Yüzer Ada", Icon = _image, ContextMenu = _menu };
        _retry.Tick += (_, _) => ShowIcon();
        ShowIcon();
        _monitors.Changed += Rebuild;
    }

    /// <summary>Oturum açılışında görev çubuğu henüz hazır olmayabilir; hazır olana kadar yeniden dener.</summary>
    private void ShowIcon()
    {
        try
        {
            // Verimlilik modu ada animasyonlarını yavaşlatır.
            _icon.ForceCreate(enablesEfficiencyMode: false);
            _retry.Stop();
        }
        catch (InvalidOperationException e)
        {
            if (!_retry.IsEnabled) Log.Error("Tepsi simgesi eklenemedi, yeniden denenecek", e);
            _retry.Start();
        }
    }

    public void Dispose()
    {
        _retry.Stop();
        _monitors.Changed -= Rebuild;
        _icon.Dispose();
        _image.Dispose();
    }

    private void Rebuild()
    {
        _menu.Items.Clear();
        foreach (var (kind, name) in new[]
        {
            (WidgetKind.Clock, "Saat ve takvim"), (WidgetKind.System, "Sistem durumu"),
            (WidgetKind.Weather, "Hava durumu"), (WidgetKind.Notes, "Notlar"),
        })
        {
            var visible = _settings.Widgets.Single(w => w.Kind == kind).Visible;
            _menu.Items.Add(Item(name, visible, () => _widgets.SetVisible(kind, !visible)));
        }
        _menu.Items.Add(Item("Widget'ları kilitle", _settings.WidgetsLocked, () => _settings.WidgetsLocked = !_settings.WidgetsLocked));
        _menu.Items.Add(new Separator());

        _menu.Items.Add(Group("Tema",
            Item("Koyu", _settings.Theme == AppTheme.Dark, () => SetTheme(AppTheme.Dark)),
            Item("Açık", _settings.Theme == AppTheme.Light, () => SetTheme(AppTheme.Light))));
        _menu.Items.Add(Group("Widget saydamlığı", [.. new[] { 0.6, 0.75, 0.9, 1.0 }.Select(o =>
            Item($"%{o * 100:0}", Math.Abs(_settings.Opacity - o) < 0.01, () =>
            {
                _settings.Opacity = o;
                ThemeManager.Apply(_settings);
            }))]));
        var current = _monitors.Resolve(_settings.MonitorId)?.Id;
        _menu.Items.Add(Group("Adanın ekranı", [.. _monitors.All().Select(m =>
            Item(m.Name, m.Id == current, () =>
            {
                _settings.MonitorId = m.Id;
                _monitorChosen();
            }))]));
        var startup = _startup.IsEnabled;
        _menu.Items.Add(Item("Windows ile başlat", startup, () => _startup.IsEnabled = !startup));
        _menu.Items.Add(new Separator());

        var exit = new MenuItem { Header = "Çıkış" };
        exit.Click += (_, _) => Application.Current.Shutdown();
        _menu.Items.Add(exit);
    }

    private void SetTheme(AppTheme theme)
    {
        _settings.Theme = theme;
        ThemeManager.Apply(_settings);
    }

    private MenuItem Item(string header, bool isChecked, Action action)
    {
        var item = new MenuItem { Header = header, IsChecked = isChecked };
        item.Click += (_, _) =>
        {
            action();
            _save();
            Rebuild();
        };
        return item;
    }

    private static MenuItem Group(string header, params MenuItem[] items)
    {
        var group = new MenuItem { Header = header };
        foreach (var item in items) group.Items.Add(item);
        return group;
    }
}
