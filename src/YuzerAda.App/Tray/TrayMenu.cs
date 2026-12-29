using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using H.NotifyIcon;
using YuzerAda.App.Island;
using YuzerAda.App.Services;
using YuzerAda.App.Themes;
using YuzerAda.App.Widgets;
using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Windows;

namespace YuzerAda.App.Tray;

public sealed class TrayMenu : IDisposable
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly WidgetManager _widgets;
    private readonly MonitorService _monitors;
    private readonly NotificationService _notifications;
    private readonly StartupService _startup = new();
    private readonly IslandWindow _island;
    private readonly AppCommands _commands;
    private readonly ServerWatch _servers;
    private readonly UpdateService _updates;
    private readonly Action _clearClipboard;
    private readonly Icon _image;
    private readonly TaskbarIcon _icon;
    private readonly ContextMenu _menu = new();
    private readonly DispatcherTimer _retry = new() { Interval = TimeSpan.FromSeconds(5) };

    public TrayMenu(AppSettings settings, Action save, WidgetManager widgets, MonitorService monitors,
        NotificationService notifications, IslandWindow island, AppCommands commands, ServerWatch servers, UpdateService updates, Action clearClipboard)
    {
        (_settings, _save, _widgets, _monitors) = (settings, save, widgets, monitors);
        (_notifications, _island, _commands, _servers, _updates, _clearClipboard) =
            (notifications, island, commands, servers, updates, clearClipboard);
        using (var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico")).Stream)
            _image = new Icon(stream);
        Rebuild();
        _icon = new TaskbarIcon { ToolTipText = "Yüzer Ada", Icon = _image, ContextMenu = _menu };
        _retry.Tick += (_, _) => ShowIcon();
        ShowIcon();
        _monitors.Changed += RebuildWhenClosed;
        _notifications.Changed += RebuildWhenClosed;
        _widgets.Changed += RebuildWhenClosed;
        _updates.Changed += RebuildWhenClosed;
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
        _monitors.Changed -= RebuildWhenClosed;
        _notifications.Changed -= RebuildWhenClosed;
        _updates.Changed -= RebuildWhenClosed;
        _icon.Dispose();
        _image.Dispose();
    }

    /// <summary>Arka plandan gelen değişiklik, kullanıcı gezinirken açık menüyü silmesin.</summary>
    public void RebuildWhenClosed()
    {
        if (!_menu.IsOpen)
        {
            Rebuild();
            return;
        }
        void OnClosed(object sender, RoutedEventArgs e)
        {
            _menu.Closed -= OnClosed;
            Rebuild();
        }
        _menu.Closed += OnClosed;
    }

    private void Rebuild()
    {
        _menu.Items.Clear();
        // İşaretli olanlar masaüstünde, diğerleri adanın içindedir.
        _menu.Items.Add(Group("Masaüstündeki widget'lar", [.. WidgetManager.Names.Select(w =>
            Item(w.Name, _widgets.IsOnDesktop(w.Kind), () => _widgets.SetVisible(w.Kind, !_widgets.IsOnDesktop(w.Kind)))),
            Item("Hepsini adaya al", false, _widgets.MoveAllToIsland)]));
        _menu.Items.Add(Item("Widget'ları kilitle", _settings.WidgetsLocked, () => _settings.WidgetsLocked = !_settings.WidgetsLocked));
        _menu.Items.Add(new Separator());

        _menu.Items.Add(IslandGroup());
        _menu.Items.Add(ShotGroup());
        _menu.Items.Add(NotificationGroup());
        _menu.Items.Add(ToolsGroup());
        // Menü kapanırken odağı geri verir; pencere ondan sonra açılsın ki klavyeyi alabilsin.
        _menu.Items.Add(Item("Görünümü düzenle…", false, () => _menu.Dispatcher.BeginInvoke(_commands.ShowLook, DispatcherPriority.Background)));
        _menu.Items.Add(Group("Tema",
            Item("Koyu", _settings.Look.Colors.Widget is null && _settings.Theme == AppTheme.Dark, () => SetTheme(AppTheme.Dark)),
            Item("Açık", _settings.Look.Colors.Widget is null && _settings.Theme == AppTheme.Light, () => SetTheme(AppTheme.Light))));
        _menu.Items.Add(Group("Widget saydamlığı", [.. new[] { 0.6, 0.75, 0.9, 1.0 }.Select(o =>
            Item($"%{o * 100:0}", Math.Abs(_settings.Opacity - o) < 0.01, () =>
            {
                _settings.Opacity = o;
                ThemeManager.Apply(_settings);
            }))]));
        _menu.Items.Add(Group("Widget boyutu", [.. new[] { 1.0, 1.25, 1.5 }.Select(o =>
            Item($"%{o * 100:0}", Math.Abs(_settings.WidgetScale - o) < 0.01, () => _widgets.SetScale(o)))]));
        var current = _monitors.Resolve(_settings.MonitorId)?.Id;
        _menu.Items.Add(Group("Adanın ekranı", [.. _monitors.All().Select(m =>
            Item(m.Name, m.Id == current, () =>
            {
                _settings.MonitorId = m.Id;
                _island.Reposition();
            }))]));
        var startup = _startup.IsEnabled;
        _menu.Items.Add(Item("Windows ile başlat", startup, () => _startup.IsEnabled = !startup));
        MenuItem Run(string header, string id) => Item(header, false, () => _menu.Dispatcher.BeginInvoke(() => _commands.Run(id), DispatcherPriority.Background));
        _menu.Items.Add(Group("Ayar yedeği", Run("Ayarları yedekle…", "settings:export"), Run("Yedekten geri yükle…", "settings:import")));
        _menu.Items.Add(Group(_updates.Available is { } update ? $"Güncelleme: {update.Version} hazır" : "Güncelleme",
            Run(_updates.Available is null ? "Şimdi denetle" : "Kur…", "update"),
            Item("Yeni sürümü günde bir kez denetle", _settings.Updates.Check, () => _settings.Updates.Check = !_settings.Updates.Check)));
        _menu.Items.Add(new Separator());

        var exit = new MenuItem { Header = "Çıkış" };
        exit.Click += (_, _) =>
        {
            if (Capture.EditorWindow.CloseAll()) Application.Current.Shutdown();
        };
        _menu.Items.Add(exit);
    }

    private MenuItem IslandGroup()
    {
        var i = _settings.Island;
        MenuItem Mode(string name, AutoHideMode mode) => Item(name, i.AutoHide == mode, () => i.AutoHide = mode);
        var group = Group("Ada",
            Mode("Her zaman görünür", AutoHideMode.Never),
            Mode("Pencere ekranı kaplayınca gizlen", AutoHideMode.WhenMaximized),
            Mode("Otomatik gizlen, olay olunca görün", AutoHideMode.Always));
        group.Items.Add(new Separator());
        group.Items.Add(Item("Adayı üst ortaya al", false, () =>
        {
            (i.X, i.Y) = (0.5, 0);
            _island.Reposition();
        }));
        group.Items.Add(Item("Saatin yanında tarih", i.ShowDate, () => i.ShowDate = !i.ShowDate));
        group.Items.Add(Item("Süre dolunca çan sesi çal", i.TimerMelody, () =>
        {
            i.TimerMelody = !i.TimerMelody;
            if (i.TimerMelody) MelodyPlayer.Play(); // Nasıl olduğu hemen duyulsun.
            else MelodyPlayer.Stop();
        }));
        group.Items.Add(Item("Caps Lock uyarısı", i.CapsLockAlert, () => i.CapsLockAlert = !i.CapsLockAlert));
        group.Items.Add(Item("Pano geçmişi", i.ClipboardHistory, () =>
        {
            i.ClipboardHistory = !i.ClipboardHistory;
            if (!i.ClipboardHistory) _clearClipboard();
        }));
        return group;
    }

    private MenuItem ShotGroup()
    {
        MenuItem Shot(string name, string id)
        {
            var key = _commands.HotkeyText(id);
            return Item(key.Length > 0 ? $"{name}  ({key})" : name, false, () => _menu.Dispatcher.BeginInvoke(() => _commands.Run(id), DispatcherPriority.Background));
        }
        return Group("Ekran görüntüsü", Shot("Bölge ya da pencere seç", "shot:region"), Shot("Tam ekran", "shot:screen"), Shot("Son bölge", "shot:last"), Shot("Bütün ekranlar", "shot:all"), Shot("Metin kopyala", "shot:text"),
            Shot("Ayarlar…", "tools:shots"));
    }

    private MenuItem ToolsGroup()
    {
        var tools = _settings.Tools;
        // Menü kapanırken odağı geri verir; pencere ondan sonra açılsın ki klavyeyi alabilsin.
        MenuItem Open(string header, Action action) => Item(header, false, () => _menu.Dispatcher.BeginInvoke(action, DispatcherPriority.Background));
        var hotkey = _commands.PaletteHotkey;
        var group = Group("Araçlar",
            Open(hotkey.Length > 0 ? $"Komut paleti  ({hotkey})" : "Komut paleti", () => _commands.Run("palette")),
            Open("Kısayol tuşları…", _commands.ShowHotkeys),
            Open("Sunucu izleme", () => _island.OpenTools(ToolsSection.Servers)));
        group.Items.Add(Group("İzleme sıklığı", [.. new (string Name, int Seconds)[] { ("15 saniye", 15), ("30 saniye", 30), ("1 dakika", 60), ("5 dakika", 300) }
            .Select(o => Item(o.Name, tools.MonitorIntervalSeconds == o.Seconds, () =>
            {
                tools.MonitorIntervalSeconds = o.Seconds;
                _servers.Sync();
            }))]));
        group.Items.Add(Group("Olay günlüğü uyarıları", [.. new (string Name, EventAlerts Value)[] { ("Kapalı", EventAlerts.Off), ("Önemli olanlar", EventAlerts.Important), ("Bütün hatalar", EventAlerts.All) }
            .Select(o => Item(o.Name, tools.EventAlerts == o.Value, () => tools.EventAlerts = o.Value))]));
        return group;
    }

    private MenuItem NotificationGroup()
    {
        var n = _settings.Notifications;
        var group = Group("Bildirimler",
            Item("Adada göster", n.Enabled, () => n.Enabled = !n.Enabled),
            Item("Yalnızca göndereni göster", n.SenderOnly, () => n.SenderOnly = !n.SenderOnly),
            Item("E-postayı Rahatsız Etmeyin açıkken de göster", n.MailDuringDoNotDisturb, () => n.MailDuringDoNotDisturb = !n.MailDuringDoNotDisturb),
            Item("Hepsini Rahatsız Etmeyin açıkken de göster", n.ShowDuringDoNotDisturb, () => n.ShowDuringDoNotDisturb = !n.ShowDuringDoNotDisturb));
        group.Items.Add(Group("Outlook randevusunu hatırlat", [.. new (string Name, int Minutes)[] { ("Kapalı", 0), ("5 dakika önce", 5), ("10 dakika önce", 10), ("15 dakika önce", 15), ("30 dakika önce", 30) }
            .Select(o => Item(o.Name, n.MeetingLead == o.Minutes, () => n.MeetingLead = o.Minutes))]));
        if (!_notifications.HasAccess)
            group.Items.Insert(0, Item("İzin ver (Windows ayarını aç)…", false, NotificationService.OpenWindowsSettings));
        if (n.Apps.Count > 0) group.Items.Add(new Separator());
        foreach (var app in n.Apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            // Alt çizgi menüde kısayol harfi sayılır.
            group.Items.Add(Item(app.Name.Replace("_", "__"), app.Allowed, () => app.Allowed = !app.Allowed));
        }
        return group;
    }

    private void SetTheme(AppTheme theme)
    {
        _settings.Theme = theme;
        // Seçilmiş kart rengi temanın önüne geçer; tema seçilince o renk bırakılır, yoksa seçim bir şey değiştirmezdi.
        _settings.Look.Colors = _settings.Look.Colors with { Widget = null };
        ThemeManager.Apply(_settings);
        _commands.RefreshLook();
    }

    private MenuItem Item(string header, bool isChecked, Action action)
    {
        var item = new MenuItem { Header = header, IsChecked = isChecked };
        item.Click += (_, _) =>
        {
            action();
            _save();
            Rebuild();
            _island.OnSettingsChanged();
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
