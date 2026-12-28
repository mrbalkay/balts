using System.Windows;
using YuzerAda.App.Hotkeys;
using YuzerAda.App.Island;
using YuzerAda.App.Look;
using YuzerAda.App.Palette;
using YuzerAda.App.Themes;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Hotkeys;
using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Todo;

namespace YuzerAda.App.Services;

/// <summary>
/// Komut paletinin ve kısayol tuşlarının çalıştırdığı her şey tek yerden geçer:
/// eylem kimliği gelir, karşılığı olan iş yapılır.
/// </summary>
public sealed class AppCommands
{
    private static readonly string[] Tabs = ["home", "notifications", "shelf", "clipboard", "apps", "widgets", "tools"];

    private readonly IslandContext _ctx;
    private readonly IslandWindow _island;
    private readonly MonitorService _monitors;
    private readonly GlobalHotkeys _hotkeys;
    private readonly Action _save;
    private PaletteWindow? _palette;
    private HotkeysWindow? _hotkeysWindow;
    private LookWindow? _lookWindow;
    private List<HotkeyRow> _shown = [];

    public AppCommands(IslandContext ctx, IslandWindow island, MonitorService monitors, GlobalHotkeys hotkeys, Action save)
    {
        (_ctx, _island, _monitors, _hotkeys, _save) = (ctx, island, monitors, hotkeys, save);
        hotkeys.Pressed += Run;
        island.LookRequested += ShowLook;
    }

    private AppSettings Settings => _ctx.Settings;

    private IEnumerable<QuickCommand> Commands => PaletteCatalog.Commands(Settings);

    /// <summary>Kısayollar penceresinde bir tuş değişti.</summary>
    public event Action? HotkeysChanged;

    /// <summary>Görünüm penceresindeki değişiklikler kaydedildi.</summary>
    public event Action? LookSaved;

    /// <summary>Kısayol atanabilen her şey: eylemler, hızlı komutlar, uygulama kısayolları.</summary>
    private List<HotkeyRow> Bindable() =>
    [
        .. AppActions.All.Where(a => a.Bindable).Select(a => new HotkeyRow(a.Id, a.Title, a.DefaultHotkey)),
        .. Commands.Select(c => new HotkeyRow(PaletteCatalog.CommandId(c), c.Name, ""))
            .Concat(Settings.Apps.Select(a => new HotkeyRow("app:" + a.Target, a.Name, "")))
            .DistinctBy(r => r.Id),
    ];

    /// <summary>Kısayolları Windows'a yeniden kaydeder; başka programın kullandığı için alınamayanların adlarını döndürür.</summary>
    public IReadOnlyList<string> ApplyHotkeys()
    {
        var rows = Bindable();
        var failed = Apply(rows);
        // Açık pencere silinmiş ya da eksik satır göstermesin.
        if (_hotkeysWindow is { } window && !rows.SequenceEqual(_shown))
        {
            window.Close();
            ShowHotkeys();
        }
        return [.. rows.Where(r => failed.Contains(r.Id)).Select(r => r.Title)];
    }

    private IReadOnlyList<string> Apply(IEnumerable<HotkeyRow> rows) =>
        _hotkeys.Apply(HotkeyMap.Effective(Settings.Tools.Hotkeys, rows.Select(r => (r.Id, r.Default))));

    private string HotkeyText(string id) =>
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
            case "agenda" when _ctx.Widgets.IsOnDesktop(WidgetKind.Agenda): Say("Takvim masaüstünde"); break;
            case "agenda": _island.OpenWidget(WidgetKind.Agenda); break;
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
        else if (Commands.FirstOrDefault(c => PaletteCatalog.CommandId(c) == id) is { } command)
            RunCommand(command);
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
        try
        {
            Clipboard.SetText(address);
            Say(address + " kopyalandı");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Say("Pano kullanımda"); // Başka bir program panoyu tutuyor.
        }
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
        if (_hotkeysWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        var bindable = _shown = Bindable();
        var actions = AppActions.All.Count(a => a.Bindable);
        List<HotkeyRow> rows = [new("", "Ada ve araçlar", ""), .. bindable.Take(actions)];
        var commands = bindable.Skip(actions).Where(r => r.Id.StartsWith("cmd:", StringComparison.Ordinal)).ToList();
        var apps = bindable.Skip(actions).Where(r => r.Id.StartsWith("app:", StringComparison.Ordinal)).ToList();
        if (commands.Count > 0) rows.AddRange([new("", "Hızlı komutlar", ""), .. commands]);
        if (apps.Count > 0) rows.AddRange([new("", "Uygulamalar", ""), .. apps]);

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
