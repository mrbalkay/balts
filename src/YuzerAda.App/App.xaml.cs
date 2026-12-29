using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Interop;
using YuzerAda.App.Capture;
using YuzerAda.App.Interop;
using YuzerAda.App.Island;
using YuzerAda.App.Services;
using YuzerAda.App.Themes;
using YuzerAda.App.Tray;
using YuzerAda.App.Widgets;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Island;
using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Markets;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Weather;

namespace YuzerAda.App;

public partial class App : Application
{
    private readonly SettingsStore _store = new(Path.Combine(Log.Folder, "settings.json"));
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private Mutex? _singleInstance;
    private AppSettings? _settings;
    private MonitorService? _monitors;
    private VolumeService? _volume;
    private VolumeService? _microphone;
    private PrivacyWatch? _privacy;
    private PowerService? _power;
    private OutlookService? _outlook;
    private NotificationService? _notifications;
    private ClipboardService? _clipboard;
    private GlobalHotkeys? _hotkeys;
    private ServerWatch? _servers;
    private ExpiryWatch? _expiry;
    private WindowsWatch? _windows;
    private CalendarWatch? _calendar;
    private HealthWatch? _health;
    private UpdateService? _updates;
    private AppCommands? _commands;
    private BackgroundWatch? _watch;
    private TrayMenu? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Beklenmeyen hata", (Exception)args.ExceptionObject);

        _singleInstance = new Mutex(true, @"Local\YuzerAda", out var isFirst);
        // Güncelleme ve ayar geri yükleme uygulamayı yeniden açar; önceki kopyanın kapanması beklenir.
        if (!isFirst && e.Args is [UpdateService.RestartArgument, ..] or [UpdateService.InstallArgument, ..])
        {
            try
            {
                isFirst = _singleInstance.WaitOne(TimeSpan.FromMinutes(10)); // Açık bir dosya penceresi kapanışı geciktirebilir.
                if (!isFirst) Log.Error("Önceki kopya kapanmadı; yeniden açılamadı", new TimeoutException());
            }
            catch (AbandonedMutexException)
            {
                isFirst = true;
            }
        }
        if (isFirst && e.Args is [UpdateService.InstallArgument, var target])
        {
            _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
            _singleInstance = null;
            UpdateService.Replace(target);
            Shutdown();
            return;
        }
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        try
        {
            Start();
        }
        catch (Exception ex)
        {
            Log.Error("Başlatılamadı", ex);
            _settings = null; // Eksik okunmuş olabilecek ayarlar çıkışta kaydedilmesin.
            MessageBox.Show($"Yüzer Ada başlatılamadı.\n\n{ex.Message}\n\nAyrıntı: {Log.Folder}\\error.log", "Yüzer Ada",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        // Çalışırken tek bir parçanın hatası tüm uygulamayı kapatmasın.
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Beklenmeyen hata", args.Exception);
            args.Handled = true;
        };
    }

    private void Start()
    {
        var settings = _settings = _store.Load();
        ThemeManager.Apply(settings);
        _monitors = new MonitorService();

        var timer = new CountdownTimer(TimeProvider.System);
        var state = new IslandState(TimeProvider.System, timer);
        var media = new MediaService();
        _volume = new VolumeService();
        _microphone = new VolumeService(NAudio.CoreAudioApi.DataFlow.Capture);
        _privacy = new PrivacyWatch();
        _notifications = new NotificationService(settings.Notifications, _outlook = new OutlookService(), Save);
        _clipboard = new ClipboardService(settings.Island);
        _calendar = new CalendarWatch(settings.Notifications, _outlook);
        var widgets = new WidgetManager(settings, Save, _monitors, () => new WeatherClient(_http, TimeProvider.System), () => new RatesClient(_http, TimeProvider.System), _calendar);
        _servers = new ServerWatch(settings.Tools);
        _expiry = new ExpiryWatch(settings.Tools, _http, Save);
        _windows = new WindowsWatch(settings.Tools, Save);
        _health = new HealthWatch(settings.Tools, Save);
        var shots = new ScreenshotService(settings.Shots, _monitors, Save);
        _updates = new UpdateService(settings.Updates, _http, Save);
        var pomodoro = new Pomodoro(timer);
        pomodoro.WorkFinished += work =>
        {
            FocusLog.Record(settings.Focus, DateTime.Now, work);
            Save();
        };
        var context = new IslandContext(settings, SaveFromIsland, state, timer, pomodoro, media, _volume, _notifications, _clipboard, widgets,
            _servers, _expiry, _windows, _calendar, _health, _microphone, _privacy, new BrightnessService(), _http);
        var island = new IslandWindow(context, _monitors);
        media.Changed += info =>
        {
            state.Media = info;
            island.Refresh();
        };
        island.Show();

        widgets.Apply();
        WatchShell(island, widgets, _monitors);

        _volume.Changed += (level, muted) => island.ShowAlert(muted
            ? new IslandAlert("mute", "Sessiz", null)
            : new IslandAlert("volume", $"%{level * 100:0}", level));
        _volume.Start();
        // Görüşme programları düzeyi kendiliğinden değiştirir; yalnızca açılıp kapanması haberdir.
        var wasMuted = false;
        _microphone.Changed += (_, muted) =>
        {
            if (muted != wasMuted) island.ShowAlert(new IslandAlert(muted ? "micoff" : "mic", muted ? "Mikrofon kapalı" : "Mikrofon açık", null));
            wasMuted = muted;
            island.Refresh();
        };
        _microphone.Start();
        wasMuted = _microphone.IsMuted;
        _privacy.Changed += island.Refresh;
        _privacy.Start();
        _power = new PowerService();
        _power.Alert += island.ShowAlert;
        _power.Start();
        _notifications.Received += island.ShowMessage;
        _watch = new BackgroundWatch(settings, Save);
        _watch.Alert += island.ShowAlert;
        _watch.Reminder += island.ShowMessage;
        // Sunucu düşünce de düzelince de ada haber verir; Rahatsız Etmeyin bunu susturmaz.
        _servers.Events += events =>
        {
            foreach (var (title, detail) in MonitorText.Announce(events)) island.ShowMessage(new IslandMessage("Sunucu izleme", title, detail));
        };
        _servers.Start();
        // Günler sürecek bir haber beş saniyede kaybolmasın: tıklanana kadar kalır.
        _expiry.Alert += (title, detail, seen) => island.ShowMessage(new IslandMessage("Süre takibi", title, detail, Sticky: true, Dismissed: () =>
        {
            seen();
            island.OpenTools(ToolsSection.Expiry);
        }));
        _expiry.Withdrawn += () => island.RemoveSticky("Süre takibi");
        _expiry.Start();
        _windows.Alert += (source, title, detail) => island.ShowMessage(new IslandMessage(source, title, detail, Dismissed: () => island.OpenTools(ToolsSection.Windows)));
        _windows.Start();
        _health.Alert += (title, detail) => island.ShowMessage(new IslandMessage("Sunucu sağlığı", title, detail, Dismissed: () => island.OpenTools(ToolsSection.Health)));
        _health.Start();
        (shots.HideIsland, shots.Island) = (island.SetHidden, () => island.NativeHandle);
        shots.Message += island.ShowMessage;
        _calendar.IsIslandHidden = () => island.IsHiddenByFullscreen;
        _calendar.Reminder += (meeting, title, text) => island.ShowMessage(new IslandMessage("Takvim", title, text, Dismissed: () => OutlookService.Open(meeting)));
        _hotkeys = new GlobalHotkeys();
        _commands = new AppCommands(context, island, _monitors, _hotkeys, Save, shots, _updates);
        _commands.RestoreRequested += Restore;
        _commands.QuitRequested += Shutdown;
        _commands.Start();
        _tray = new TrayMenu(settings, Save, widgets, _monitors, _notifications, island, _commands, _servers, _updates, _clipboard.Clear);
        _commands.HotkeysChanged += _tray.RebuildWhenClosed;
        _commands.LookSaved += _tray.RebuildWhenClosed;
        _ = media.StartAsync();
        _outlook.Start();
        _updates.Start();
        _ = _notifications.StartAsync();
    }

    /// <summary>
    /// Widget'lar masaüstü penceresine bağlıdır; Gezgin kapanınca Windows onları da kapatır, dönünce yeniden açılırlar.
    /// Çalışma alanı değişince (görev çubuğu) pencereler yeniden yerleşir.
    /// </summary>
    private static void WatchShell(IslandWindow island, WidgetManager widgets, MonitorService monitors)
    {
        var taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        HwndSource.FromHwnd(new WindowInteropHelper(island).Handle)!.AddHook((nint _, int msg, nint wParam, nint _, ref bool _) =>
        {
            if (msg == taskbarCreated) island.Dispatcher.BeginInvoke(widgets.Apply);
            if (msg == NativeMethods.WM_SETTINGCHANGE && wParam == NativeMethods.SPI_SETWORKAREA) monitors.NotifyChanged();
            return 0;
        });
    }

    /// <summary>Adadan değişen ayar tepsi menüsüne de yansır.</summary>
    private void SaveFromIsland()
    {
        if (_settings is not null) PaletteCatalog.Prune(_settings);
        Save();
        _tray?.RebuildWhenClosed();
        _commands?.ApplyHotkeys(); // Silinen komutun kısayolu boşta kalmasın, eklenenin kayıtlı kısayolu çalışsın.
    }

    /// <summary>Ayarları yedektekilerle değiştirip uygulamayı yeniden açar. Şimdiki dosya yanında saklanır.</summary>
    private void Restore(AppSettings restored)
    {
        if (!EditorWindow.CloseAll()) return;
        Save();
        try
        {
            var current = Path.Combine(Log.Folder, "settings.json");
            File.Copy(current, Path.Combine(Log.Folder, "settings.onceki.json"), overwrite: true);
            _store.Save(restored);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("Yedek geri yüklenemedi", e);
            MessageBox.Show($"Yedek geri yüklenemedi; ayarların değişmedi.\n\n{e.Message}", "Yüzer Ada", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _settings = null; // Kapanırken eski ayarlar geri yüklenenin üzerine yazılmasın.
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { UpdateService.RestartArgument } })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            Log.Error("Yeniden açılamadı", e);
            MessageBox.Show("Yedek geri yüklendi ama Yüzer Ada kendini yeniden açamadı. Programı elle aç.", "Yüzer Ada", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        Shutdown();
    }

    private void Save()
    {
        if (_settings is null) return;
        try
        {
            _store.Save(_settings);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error("Ayarlar kaydedilemedi", e);
        }
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        Save();
        EditorWindow.IsSessionEnding = !e.Cancel;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Save();
        _tray?.Dispose();
        _watch?.Dispose();
        _hotkeys?.Dispose();
        _servers?.Dispose();
        _expiry?.Dispose();
        _health?.Dispose();
        _updates?.Dispose();
        _windows?.Dispose();
        _calendar?.Dispose();
        _clipboard?.Dispose();
        _notifications?.Dispose();
        _outlook?.Dispose();
        _power?.Dispose();
        _volume?.Dispose();
        _microphone?.Dispose();
        _privacy?.Dispose();
        _monitors?.Dispose();
        _http.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
