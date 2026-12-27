using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.App.Services;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Weather;

namespace YuzerAda.App.Widgets;

/// <summary>Ayarlarda görünür olan her widget için bir pencere tutar.</summary>
public sealed class WidgetManager(AppSettings settings, Action save, MonitorService monitors, Func<WeatherClient> weather)
{
    private readonly Dictionary<WidgetKind, WidgetWindow> _open = [];
    private DispatcherTimer? _attach;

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
    }

    public void SetScale(double scale)
    {
        settings.WidgetScale = scale;
        save();
        foreach (var window in _open.Values.ToList()) window.Close();
        Apply();
    }

    private void Open(WidgetKind kind)
    {
        var window = new WidgetWindow(kind, CreateContent(kind), settings, save, monitors)
        {
            Neighbours = self => [.. _open.Values.Where(o => o != self).Select(o => o.Bounds)],
        };
        _open[kind] = window;
        window.Closed += (_, _) => _open.Remove(kind);
        window.Show();
    }

    private UserControl CreateContent(WidgetKind kind) => kind switch
    {
        WidgetKind.Clock => new ClockWidget(),
        WidgetKind.System => new SystemWidget(),
        WidgetKind.Weather => new WeatherWidget(settings, save, weather),
        WidgetKind.Notes => new NotesWidget(settings, save),
        WidgetKind.Todo => new TodoWidget(settings, save),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
