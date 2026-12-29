using System.Windows;
using Microsoft.Win32;
using YuzerAda.App.Capture;
using YuzerAda.App.Hotkeys;
using YuzerAda.App.Island;
using YuzerAda.App.Look;
using YuzerAda.App.Palette;
using YuzerAda.App.Themes;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Hotkeys;
using YuzerAda.Core.Island;
using YuzerAda.Core.Remote;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Todo;
using YuzerAda.Core.Tools;
using YuzerAda.Core.Updates;

namespace YuzerAda.App.Services;

/// <summary>
/// Komut paletinin ve kısayol tuşlarının çalıştırdığı her şey tek yerden geçer:
/// eylem kimliği gelir, karşılığı olan iş yapılır.
/// </summary>
public sealed class AppCommands
{
    private static readonly string[] Tabs = ["home", "notifications", "shelf", "clipboard", "apps", "widgets", "tools", "control"];

    private readonly IslandContext _ctx;
    private readonly IslandWindow _island;
    private readonly MonitorService _monitors;
    private readonly GlobalHotkeys _hotkeys;
    private readonly Action _save;
    private readonly ScreenshotService _shots;
    private readonly UpdateService _updates;
    private PaletteWindow? _palette;
    private HotkeysWindow? _hotkeysWindow;
    private LookWindow? _lookWindow;
    private List<HotkeyRow> _shown = [];

    public AppCommands(IslandContext ctx, IslandWindow island, MonitorService monitors, GlobalHotkeys hotkeys, Action save, ScreenshotService shots, UpdateService updates)
    {
        (_ctx, _island, _monitors, _hotkeys, _save) = (ctx, island, monitors, hotkeys, save);
        (_shots, _updates) = (shots, updates);
        (ctx.Links.Run, ctx.Links.HotkeyText) = (Run, HotkeyText);
        updates.Found += update => _island.ShowMessage(new IslandMessage("Güncelleme", $"Sürüm {update.Version} hazır", "kurmak için tıkla", Dismissed: () =>
        {
            updates.Seen(update);
            AskInstall(update);
        }));
        hotkeys.Pressed += Run;
        island.LookRequested += ShowLook;
    }

    private AppSettings Settings => _ctx.Settings;

    private IEnumerable<QuickCommand> Commands => PaletteCatalog.Commands(Settings);

    /// <summary>Kısayollar penceresinde bir tuş değişti.</summary>
    public event Action? HotkeysChanged;

    /// <summary>Uygulama kapanıp yeniden açılmalı. Değer verilirse ayarların yerine o konur.</summary>
    public event Action<AppSettings>? RestoreRequested;

    /// <summary>Yeni sürüm kendini kurmak için uygulamanın kapanmasını bekliyor.</summary>
    public event Action? QuitRequested;

    /// <summary>Görünüm penceresindeki değişiklikler kaydedildi.</summary>
    public event Action? LookSaved;

    /// <summary>Kısayol atanabilen her şey: eylemler, hızlı komutlar, hazır metinler, uyandırılacak cihazlar, uzak bağlantılar, uygulama kısayolları.</summary>
    private List<HotkeyRow> Bindable() =>
    [
        .. AppActions.All.Where(a => a.Bindable).Select(a => new HotkeyRow(a.Id, a.Title, a.DefaultHotkey)),
        .. Commands.Select(c => new HotkeyRow(PaletteCatalog.CommandId(c), c.Name, ""))
            .Concat(Settings.Tools.Snippets.Select(s => new HotkeyRow(PaletteCatalog.SnippetId(s), s.Name, "")))
            .Concat(Settings.Tools.WakeDevices.Select(d => new HotkeyRow("wake:" + d.Mac, d.Name, "")))
            .Concat(Settings.Tools.Remotes.Select(r => new HotkeyRow(RemoteConnections.Id(r), $"{(r.Kind == RemoteKind.Rdp ? "RDP" : "SSH")}: {r.Name}", "")))
            .Concat(Settings.Apps.Select(a => new HotkeyRow("app:" + a.Target, a.Name, "")))
            .DistinctBy(r => r.Id),
    ];

    /// <summary>Kısayolları Windows'a yeniden kaydeder.</summary>
    public void ApplyHotkeys()
    {
        var rows = Bindable();
        Apply(rows);
        // Açık pencere silinmiş ya da eksik satır göstermesin.
        if (_hotkeysWindow is { } window && !rows.SequenceEqual(_shown))
        {
            window.Close();
            ShowHotkeys();
        }
    }

    /// <summary>
    /// Açılışta kısayolları alır. Paletin varsayılan tuşu başka bir programdaysa boş bir tuş seçilip saklanır;
    /// kullanıcının kendi seçtiği tuşa dokunulmaz.
    /// </summary>
    public void Start()
    {
        const string palette = "palette";
        var rows = Bindable();
        if (HotkeyMap.YieldDefaults(Settings.Tools.Hotkeys, [.. rows.Select(r => (r.Id, r.Default))])) _save();
        var failed = Apply(rows);
        if (failed.Contains(palette) && !Settings.Tools.Hotkeys.ContainsKey(palette))
        {
            var known = rows.Select(r => (r.Id, r.Default)).ToList();
            if (HotkeyMap.FirstFree(Settings.Tools.Hotkeys, known, palette, AppActions.PaletteAlternatives, _hotkeys.CanRegister) is { } free)
            {
                HotkeyMap.Assign(Settings.Tools.Hotkeys, palette, free, AppActions.Find(palette)!.DefaultHotkey);
                _save();
                failed = Apply(rows);
                // Bir kez söylenir; oturum açılırken kaçmasın diye tıklanana kadar durur.
                _island.ShowMessage(new IslandMessage("Kısayol", PaletteHotkey, "Komut paletinin yeni tuşu · değiştirmek için tıkla", Sticky: true, Dismissed: ShowHotkeys));
            }
        }
        failed = FreeShotKeys(rows, failed);
        var taken = rows.Where(r => failed.Contains(r.Id)).Select(r => r.Title).ToList();
        if (taken.Count > 0)
            _island.ShowMessage(new IslandMessage("Kısayol", "Tuş başka programda", string.Join(", ", taken) + " · değiştirmek için tıkla", Dismissed: ShowHotkeys));
    }

    /// <summary>
    /// PrintScreen tuşları başka bir programdaysa (Greenshot, ShareX) bölge seçmeye boş bir tuş bulunur, kalanlar tuşsuz bırakılır.
    /// Kullanıcının kendi seçtiği tuşlara dokunulmaz.
    /// </summary>
    private IReadOnlyList<string> FreeShotKeys(List<HotkeyRow> rows, IReadOnlyList<string> failed)
    {
        const string region = "shot:region";
        var stored = Settings.Tools.Hotkeys;
        var taken = failed.Where(id => id.StartsWith("shot:", StringComparison.Ordinal) && !stored.ContainsKey(id)).ToList();
        if (taken.Count == 0) return failed;
        var known = rows.Select(r => (r.Id, r.Default)).ToList();
        foreach (var id in taken)
            HotkeyMap.Assign(stored, id, id == region ? HotkeyMap.FirstFree(stored, known, id, AppActions.ShotAlternatives, _hotkeys.CanRegister) : null, AppActions.Find(id)!.DefaultHotkey);
        _save();
        var key = HotkeyText(region);
        _island.ShowMessage(new IslandMessage("Kısayol", key.Length > 0 ? key : "ekran görüntüsü tuşu yok", "Ekran görüntüsü · bazı tuşlar başka programda · değiştirmek için tıkla", Sticky: true, Dismissed: ShowHotkeys));
        return Apply(rows);
    }

    private IReadOnlyList<string> Apply(IEnumerable<HotkeyRow> rows) =>
        _hotkeys.Apply(HotkeyMap.Effective(Settings.Tools.Hotkeys, rows.Select(r => (r.Id, r.Default))));

    public string HotkeyText(string id) =>
        HotkeyMap.Resolve(Settings.Tools.Hotkeys, id, AppActions.Find(id)?.DefaultHotkey ?? "")?.Display(GlobalHotkeys.KeyName) ?? "";

    public string PaletteHotkey => HotkeyText("palette");

    public void Run(string id)
    {
        var pomodoro = _ctx.Pomodoro;
        switch (id)
        {
            case "island": _island.Toggle(); break;
            case "palette": TogglePalette(); break;
            case "note": TogglePalette("not: "); break;
            case "todo": TogglePalette("yap: "); break;
            case "hotkeys": ShowHotkeys(); break;
            case "look": ShowLook(); break;
            case "pomodoro" when pomodoro.Phase != PomodoroPhase.Off:
                pomodoro.Stop();
                Say("Pomodoro durdu");
                break;
            case "pomodoro":
                _ctx.State.DismissTimerFinished();
                pomodoro.Start(TimeSpan.FromMinutes(Settings.Island.PomodoroWork), TimeSpan.FromMinutes(Settings.Island.PomodoroBreak));
                Say(Pomodoro.Announce(pomodoro.Phase, pomodoro.Round, _ctx.Timer.Remaining));
                break;
            case "timer:stop": pomodoro.Stop(); _ctx.State.DismissTimerFinished(); _island.Refresh(); break;
            case "watch:check": _ctx.Servers.CheckNow(); _island.OpenTools(ToolsSection.Servers); break;
            case "ip:copy": CopyAddress(); break;
            case "tools:servers": _island.OpenTools(ToolsSection.Servers); break;
            case "tools:expiry": _island.OpenTools(ToolsSection.Expiry); break;
            case "tools:windows": _island.OpenTools(ToolsSection.Windows); break;
            case "tools:processes": _island.OpenTools(ToolsSection.Processes); break;
            case "tools:snippets": _island.OpenTools(ToolsSection.Snippets); break;
            case "tools:password": _island.OpenTools(ToolsSection.Password); break;
            case "tools:subnet": _island.OpenTools(ToolsSection.Subnet); break;
            case "tools:wake": _island.OpenTools(ToolsSection.Wake); break;
            case "tools:remote": _island.OpenTools(ToolsSection.Remote); break;
            case "tools:health": _island.OpenTools(ToolsSection.Health); break;
            case "tools:directory": _island.OpenTools(ToolsSection.Directory); break;
            case "tools:shots": _island.OpenTools(ToolsSection.Shots); break;
            case "shot:region": _shots.Take(ShotKind.Region); break;
            case "shot:window": _shots.Take(ShotKind.Window); break;
            case "shot:screen": _shots.Take(ShotKind.Screen); break;
            case "shot:last": _shots.Take(ShotKind.Last); break;
            case "shot:all": _shots.Take(ShotKind.All); break;
            case "shot:text": _shots.Take(ShotKind.Text); break;
            case "mic" when !_ctx.Microphone.IsAvailable: Say("Mikrofon yok"); break;
            case "mic": _ctx.Microphone.ToggleMute(); break;
            case "settings:export": ExportSettings(); break;
            case "settings:import": ImportSettings(); break;
            case "update": CheckUpdate(); break;
            case "agenda": OpenWidget(WidgetKind.Agenda, "Takvim"); break;
            case "world": OpenWidget(WidgetKind.World, "Dünya saatleri"); break;
            case "rates": OpenWidget(WidgetKind.Rates, "Döviz ve altın"); break;
            case "tools:network": _island.OpenTools(ToolsSection.Network); break;
            case "tools:commands": _island.OpenTools(ToolsSection.Commands); break;
            default: RunOther(id); break;
        }
    }

    private void RunOther(string id)
    {
        if (id.StartsWith("timer:", StringComparison.Ordinal) && int.TryParse(id.AsSpan(6), out var minutes)) StartTimer(TimeSpan.FromMinutes(minutes));
        else if (id.StartsWith("tab:", StringComparison.Ordinal)) _island.Open(Array.IndexOf(Tabs, id[4..]));
        else if (id.StartsWith("monitor:", StringComparison.Ordinal)) OpenWeb(id["monitor:".Length..]);
        else if (id.StartsWith("note:", StringComparison.Ordinal)) OpenNote(id);
        else if (id.StartsWith("app:", StringComparison.Ordinal))
        {
            var target = id[4..];
            if (ShellApps.IsFile(target)) AppLauncher.Open(target);
            else AppLauncher.OpenApp(target);
        }
        else if (id.StartsWith("wake:", StringComparison.Ordinal)) Wake(id["wake:".Length..]);
        else if (Settings.Tools.Remotes.Find(r => RemoteConnections.Id(r) == id) is { } remote)
            RunCommand(RemoteConnections.Command(remote));
        else if (Settings.Tools.Snippets.Find(s => PaletteCatalog.SnippetId(s) == id) is { } snippet)
            Say(ClipboardService.TryCopy(Snippets.Expand(snippet.Text, DateTime.Now)) ? $"{snippet.Name} kopyalandı" : "Pano kullanımda");
        else if (Commands.FirstOrDefault(c => PaletteCatalog.CommandId(c) == id) is { } command)
            RunCommand(command);
    }

    private void ExportSettings()
    {
        var dialog = new SaveFileDialog { Title = "Ayarları yedekle", FileName = $"Yüzer Ada ayarları {DateTime.Now:yyyy-MM-dd}.json", Filter = "Yüzer Ada ayarları (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            SettingsStore.Write(dialog.FileName, Settings);
            Say("Ayarlar yedeklendi");
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            Log.Error("Ayarlar yedeklenemedi", e);
            MessageBox.Show($"Yedek yazılamadı.\n\n{e.Message}", "Yüzer Ada", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ImportSettings()
    {
        var dialog = new OpenFileDialog { Title = "Ayar yedeğini seç", Filter = "Yüzer Ada ayarları (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        AppSettings? restored = null;
        try
        {
            restored = SettingsStore.Read(dialog.FileName);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            Log.Error("Yedek okunamadı", e);
        }
        if (restored is null)
        {
            MessageBox.Show("Bu dosya okunamadı ya da bir Yüzer Ada ayar yedeği değil. Ayarların değişmedi.", "Yüzer Ada", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show("Şimdiki ayarların, notların ve listelerin yedektekilerle değiştirilecek ve Yüzer Ada yeniden açılacak.\n\nŞimdiki hâli settings.onceki.json adıyla saklanır. Devam edilsin mi?", "Yedekten geri yükle",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) RestoreRequested?.Invoke(restored);
    }

    private async void CheckUpdate()
    {
        try
        {
            Say("Güncelleme denetleniyor…");
            var reached = await _updates.CheckAsync();
            if (_updates.Available is { } update)
            {
                _updates.Seen(update);
                AskInstall(update);
            }
            else Say(reached ? $"Güncel: sürüm {UpdateService.Current}" : "GitHub'a ulaşılamadı");
        }
        catch (Exception e)
        {
            Log.Error("Güncelleme denetlenemedi", e);
        }
    }

    private async void AskInstall(UpdateInfo update)
    {
        try
        {
            var text = $"Yüzer Ada {update.Version} kurulsun mu? Şimdiki sürüm {UpdateService.Current}.\n\n{(update.Notes.Length > 0 ? update.Notes + "\n\n" : "")}{update.Size / 1024 / 1024} MB indirilecek, sonra ada kapanıp yeniden açılacak. Ayarların korunur.";
            if (MessageBox.Show(text, "Yüzer Ada güncellemesi", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Say("Güncelleme indiriliyor…");
            if (await _updates.InstallAsync(update, EditorWindow.CloseAll) is { } error) MessageBox.Show(error, "Yüzer Ada güncellemesi", MessageBoxButton.OK, MessageBoxImage.Warning);
            else QuitRequested?.Invoke();
        }
        catch (Exception e)
        {
            Log.Error("Güncelleme kurulamadı", e);
        }
    }

    private void OpenWidget(WidgetKind kind, string name)
    {
        if (_ctx.Widgets.IsOnDesktop(kind)) Say(name + " masaüstünde");
        else _island.OpenWidget(kind);
    }

    private async void Wake(string mac)
    {
        try
        {
            var name = Settings.Tools.WakeDevices.Find(d => d.Mac == mac)?.Name ?? mac;
            Say(await Task.Run(() => WakeSender.Send(mac)) ? $"{name}: uyandırma isteği gönderildi" : "Ağ bağlantısı yok");
        }
        catch (Exception e)
        {
            Log.Error("Uyandırma isteği gönderilemedi", e);
            Say("İstek gönderilemedi");
        }
    }

    private async void OpenWeb(string address)
    {
        try
        {
            if (WebConsole.NeedsSearch(address)) Say("Web arayüzü aranıyor…");
            if (await WebConsole.OpenAsync(address)) return;
            _island.ShowMessage(new IslandMessage("Sunucu izleme", "Web arayüzü bulunamadı", address));
        }
        catch (Exception e)
        {
            Log.Error("Web arayüzü açılamadı", e);
        }
    }

    private void OpenNote(string id)
    {
        if (int.TryParse(id.AsSpan("note:".Length), out var page)) _ctx.Widgets.ShowNote(page);
        if (_ctx.Widgets.IsOnDesktop(WidgetKind.Notes)) Say("Not masaüstünde açıldı");
        else _island.OpenWidget(WidgetKind.Notes);
    }

    /// <summary>Yönetici onayı beklenirken ada donmasın diye arka planda başlatılır.</summary>
    private async void RunCommand(QuickCommand command)
    {
        try
        {
            if (await Task.Run(() => CommandRunner.Run(command)) is { } error)
                _island.ShowMessage(new IslandMessage("Hızlı komut", command.Name, error));
        }
        catch (Exception e)
        {
            Log.Error("Komut çalıştırılamadı", e);
        }
    }

    private void RunInput(PaletteInput input)
    {
        switch (input)
        {
            case PaletteInput.Timer timer:
                StartTimer(timer.Duration);
                break;
            case PaletteInput.Note note:
                Settings.Notes = Settings.Notes.Length == 0 ? note.Text : Settings.Notes.TrimEnd('\r', '\n') + Environment.NewLine + note.Text;
                Changed("Not eklendi");
                break;
            case PaletteInput.Todo todo:
                Settings.Todos.Add(TodoParser.Parse(todo.Text, DateTime.Now));
                Changed("Yapılacak eklendi");
                break;
            case PaletteInput.Net net:
                _island.RunNet(net.Tool, net.Target);
                break;
        }
    }

    private void RunItem(PaletteItem item)
    {
        PaletteSearch.Remember(Settings.Tools.Recent, item.Id);
        _save();
        Run(item.Id);
    }

    private void StartTimer(TimeSpan duration)
    {
        _ctx.Pomodoro.Stop(); // Tek seferlik süre döngüye girmesin.
        _ctx.State.DismissTimerFinished();
        _ctx.Timer.Start(duration);
        _island.Refresh();
    }

    private void Changed(string text)
    {
        _save();
        _ctx.Widgets.NotifyDataChanged();
        Say(text);
    }

    private void Say(string text)
    {
        _island.ShowAlert(new IslandAlert("info", text, null));
        _island.Refresh();
    }

    private void CopyAddress()
    {
        if (NetTools.PrimaryAddress() is not { } address)
        {
            Say("Ağ bağlantısı yok");
            return;
        }
        Say(ClipboardService.TryCopy(address) ? address + " kopyalandı" : "Pano kullanımda");
    }

    /// <summary>Kısayola ikinci kez basılınca kapanır; "not ekle" kısayolu açık palete ön ekini yazar.</summary>
    private void TogglePalette(string text = "")
    {
        if (_palette is { } open)
        {
            if (text.Length > 0) open.SetText(text);
            else open.Dismiss();
            return;
        }
        var items = PaletteCatalog.Build(Settings).Where(i => i.Id != "palette").ToList();
        var palette = _palette = new PaletteWindow(items, Settings.Tools.Recent, HotkeyText, RunItem, RunInput, text);
        palette.Closed += (_, _) =>
        {
            if (_palette == palette) _palette = null;
        };
        palette.ShowOn(_monitors.Resolve(Settings.MonitorId));
    }

    public void ShowLook()
    {
        if (_lookWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        var window = _lookWindow = new LookWindow(Settings.Look, () =>
        {
            ThemeManager.Apply(Settings);
            _island.ApplyLook();
            _island.Preview();
        }, () =>
        {
            _save();
            LookSaved?.Invoke();
        });
        window.Closed += (_, _) =>
        {
            if (_lookWindow == window) _lookWindow = null;
        };
        window.PlaceBeside(Settings.Island.X);
        window.Show();
        window.Activate();
        _island.Preview();
    }

    /// <summary>Görünüm başka yerden değişti; açık pencere eski değerleri göstermesin.</summary>
    public void RefreshLook() => _lookWindow?.ShowAll();

    public void ShowHotkeys()
    {
        _island.RemoveSticky("Kısayol"); // Pencere açıldı; haberin işi bitti.
        if (_hotkeysWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        var bindable = _shown = Bindable();
        var actions = AppActions.All.Count(a => a.Bindable);
        List<HotkeyRow> rows = [new("", "Ada ve araçlar", ""), .. bindable.Take(actions)];
        foreach (var (prefix, title) in new[] { ("cmd:", "Hızlı komutlar"), ("text:", "Hazır metinler"), ("wake:", "Ağdan uyandır"), ("remote:", "Uzak bağlantılar"), ("app:", "Uygulamalar") })
        {
            var group = bindable.Skip(actions).Where(r => r.Id.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            if (group.Count > 0) rows.AddRange([new("", title, ""), .. group]);
        }

        var window = _hotkeysWindow = new HotkeysWindow(Settings.Tools.Hotkeys, rows, _hotkeys, () =>
        {
            _save();
            var failed = Apply(Bindable());
            HotkeysChanged?.Invoke();
            return failed;
        });
        window.Closed += (_, _) =>
        {
            if (_hotkeysWindow == window) _hotkeysWindow = null;
        };
        window.Show();
        window.Activate();
    }
}
