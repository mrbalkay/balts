using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.App.Services;
using YuzerAda.Core.Markets;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Weather;

namespace YuzerAda.App.Widgets;

/// <summary>Ayarlarda görünür olan her widget için bir pencere tutar.</summary>
public sealed class WidgetManager(AppSettings settings, Action save, MonitorService monitors, Func<WeatherClient> weather, Func<RatesClient> rates, CalendarWatch calendar)
{
    private readonly Dictionary<WidgetKind, WidgetWindow> _open = [];
    private DispatcherTimer? _attach;

    public static IReadOnlyList<(WidgetKind Kind, string Name)> Names { get; } =
    [
        (WidgetKind.Clock, "Saat ve takvim"), (WidgetKind.System, "Sistem durumu"), (WidgetKind.Weather, "Hava durumu"),
        (WidgetKind.Notes, "Notlar"), (WidgetKind.Todo, "Yapılacaklar"), (WidgetKind.Agenda, "Takvim"),
        (WidgetKind.World, "Dünya saatleri"), (WidgetKind.Rates, "Döviz ve altın"),
    ];

    /// <summary>Bir widget adadan masaüstüne veya masaüstünden adaya geçti.</summary>
    public event Action? Changed;

    /// <summary>Notlar veya yapılacaklar widget'ın dışından değişti (komut paleti); açık olanlar yeniden okusun.</summary>
    public event Action? DataChanged;

    public void NotifyDataChanged() => DataChanged?.Invoke();

    /// <summary>Not widget'ında açık olan sayfa.</summary>
    public int NotesPage { get; set; }

    /// <summary>Not widget'ını, adada da masaüstünde de olsa, bu sayfaya getirir.</summary>
    public void ShowNote(int page)
    {
        NotesPage = page;
        NotifyDataChanged();
    }

    /// <summary>Sürüklenen widget adanın üstünde mi?</summary>
    public Func<bool> IsOverIsland { get; set; } = () => false;

    /// <summary>Masaüstünde olmayan widget adanın içindedir.</summary>
    public bool IsOnDesktop(WidgetKind kind) => settings.Widgets.Single(w => w.Kind == kind).Visible;

    /// <summary>Adadan dışarı sürüklenen widget'ı imlecin altında açar ve sürüklemeyi sürdürür.</summary>
    public void MoveToDesktop(WidgetKind kind, double x, double y)
    {
        var own = settings.Widgets.Single(w => w.Kind == kind);
        (own.X, own.Y) = (x - 60, y - 20);
        own.Visible = true;
        Open(kind, keepPosition: true);
        _open[kind].ContinueDrag();
        save();
        Changed?.Invoke();
    }

    /// <summary>Gezgin yeniden başlayınca kapanan pencereleri de geri açar.</summary>
    public void Apply()
    {
        if (_attach is null)
        {
            _attach = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _attach.Tick += (_, _) =>
            {
                foreach (var window in _open.Values) window.AttachToDesktop();
            };
            _attach.Start();
        }
        foreach (var w in settings.Widgets)
        {
            if (w.Visible && !_open.ContainsKey(w.Kind)) Open(w.Kind);
            else if (!w.Visible && _open.TryGetValue(w.Kind, out var window)) window.Close();
        }
    }

    public void SetVisible(WidgetKind kind, bool on)
    {
        settings.Widgets.Single(w => w.Kind == kind).Visible = on;
        save();
        Apply();
        Changed?.Invoke();
    }

    public void MoveAllToIsland()
    {
        foreach (var w in settings.Widgets) w.Visible = false;
        save();
        Apply();
        Changed?.Invoke();
    }

    public void SetScale(double scale)
    {
        settings.WidgetScale = scale;
        save();
        foreach (var window in _open.Values.ToList()) window.Close();
        Apply();
    }

    private void Open(WidgetKind kind, bool keepPosition = false)
    {
        var window = new WidgetWindow(kind, CreateContent(kind), settings, save, monitors, keepPosition)
        {
            Neighbours = self => [.. _open.Values.Where(o => o != self).Select(o => o.Bounds)],
            IsOverIsland = () => IsOverIsland(),
            ReturnToIsland = () => SetVisible(kind, false),
        };
        _open[kind] = window;
        window.Closed += (_, _) => _open.Remove(kind);
        window.Show();
    }

    public UserControl CreateContent(WidgetKind kind) => kind switch
    {
        WidgetKind.Clock => new ClockWidget(),
        WidgetKind.System => new SystemWidget(),
        WidgetKind.Weather => new WeatherWidget(settings, save, weather),
        WidgetKind.Notes => new NotesWidget(settings, save, this),
        WidgetKind.Todo => new TodoWidget(settings, save, this),
        WidgetKind.Agenda => new AgendaWidget(calendar),
        WidgetKind.World => new WorldWidget(settings, save),
        WidgetKind.Rates => new RatesWidget(settings, save, rates),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
