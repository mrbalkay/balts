using YuzerAda.Core.Capture;
using YuzerAda.Core.Clocks;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Island;
using YuzerAda.Core.Markets;
using YuzerAda.Core.Todo;
using YuzerAda.Core.Updates;

namespace YuzerAda.Core.Settings;

public enum WidgetKind { Clock, System, Weather, Notes, Todo, Agenda, World, Rates }

public enum AppTheme { Dark, Light }

public sealed class WidgetSettings
{
    public WidgetKind Kind { get; set; }
    public bool Visible { get; set; }

    /// <summary>Fiziksel piksel; null ise widget henüz yerleştirilmedi.</summary>
    public double? X { get; set; }
    public double? Y { get; set; }
}

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public double Opacity { get; set; } = 0.9;
    public bool WidgetsLocked { get; set; }
    public string? MonitorId { get; set; }
    public double WidgetScale { get; set; } = 1;
    public IslandSettings Island { get; set; } = new();

    /// <summary>İlk not sayfası; diğerleri MoreNotes içindedir.</summary>
    public string Notes { get; set; } = "";
    public List<string> MoreNotes { get; set; } = [];
    public List<TodoItem> Todos { get; set; } = [];
    public List<string> Shelf { get; set; } = [];
    public List<AppShortcut> Apps { get; set; } = [];
    public string? City { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public NotificationSettings Notifications { get; set; } = new();
    public List<WidgetSettings> Widgets { get; set; } = [];
    public ToolSettings Tools { get; set; } = new();
    public LookSettings Look { get; set; } = new();
    public ShotSettings Shots { get; set; } = new();
    public UpdateSettings Updates { get; set; } = new();

    /// <summary>Dünya saatleri widget'ındaki şehirler (WorldClock.All içindeki adlar).</summary>
    public List<string> Cities { get; set; } = [.. WorldClock.Defaults];

    /// <summary>Döviz ve altın widget'ındakiler (Currencies.All içindeki kodlar).</summary>
    public List<string> Currencies { get; set; } = [.. Markets.Currencies.Defaults];

    /// <summary>Pomodoro istatistiği (FocusLog).</summary>
    public Dictionary<string, FocusDay> Focus { get; set; } = [];

    /// <summary>Elle düzenlenmiş veya eski dosyalardaki eksik ve sınır dışı değerleri düzeltir.</summary>
    internal AppSettings Normalize()
    {
        if (!Enum.IsDefined(Theme)) Theme = AppTheme.Dark;
        Opacity = Math.Clamp(Opacity, 0.3, 1.0);
        Notes ??= "";
        MoreNotes = (MoreNotes ?? []).Select(n => n ?? "").ToList();
        Todos = (Todos ?? []).Where(t => t is { Text: not null }).ToList();
        Shelf = (Shelf ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        Apps = (Apps ?? []).Where(a => a is { Name: not null } && !string.IsNullOrWhiteSpace(a.Target)).ToList();
        WidgetScale = Math.Clamp(WidgetScale, 0.75, 2);
        Island ??= new IslandSettings();
        (Island.X, Island.Y) = (Math.Clamp(Island.X, 0, 1), Math.Clamp(Island.Y, 0, 1));
        (Island.PomodoroWork, Island.PomodoroBreak) = (Math.Clamp(Island.PomodoroWork, 1, 180), Math.Clamp(Island.PomodoroBreak, 1, 60));
        if (!Enum.IsDefined(Island.AutoHide)) Island.AutoHide = AutoHideMode.Never;
        (Tools ??= new ToolSettings()).Normalize();
        if (Island.Hotkey)
        {
            Tools.Hotkeys.TryAdd("island", "Ctrl+Shift+Space");
            Island.Hotkey = false;
        }
        PaletteCatalog.Prune(this);
        (Look ??= new LookSettings()).Normalize();
        (Shots ??= new ShotSettings()).Normalize();
        Updates ??= new UpdateSettings();
        Cities = (Cities ?? [.. WorldClock.Defaults]).Where(c => c is not null && WorldClock.Find(c) is not null).Distinct().Take(WorldClock.Limit).ToList();
        Currencies = (Currencies ?? [.. Markets.Currencies.Defaults]).Where(c => c is not null && Markets.Currencies.Find(c) is not null).Distinct().ToList();
        Focus = FocusLog.Clean(Focus);
        Notifications ??= new NotificationSettings();
        Notifications.MeetingLead = Math.Clamp(Notifications.MeetingLead, 0, 120);
        Notifications.Apps = (Notifications.Apps ?? []).Where(a => a is { Id: not null, Name: not null }).ToList();
        Widgets = (Widgets ?? []).Where(w => w is not null && Enum.IsDefined(w.Kind)).DistinctBy(w => w.Kind).ToList();
        foreach (var kind in Enum.GetValues<WidgetKind>())
        {
            if (Widgets.All(w => w.Kind != kind))
                Widgets.Add(new WidgetSettings { Kind = kind });
        }
        return this;
    }
}
