using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.App.Widgets;
using YuzerAda.Core.Health;

namespace YuzerAda.App.Island;

/// <summary>Uzak Windows sunucularının diski, belleği ve durmuş hizmetleri. Satıra tıklayınca ayrıntısı açılır.</summary>
public partial class HealthView : UserControl
{
    private readonly IslandContext _ctx;
    private readonly HealthWatch _watch;
    private string? _open;

    public HealthView(IslandContext ctx)
    {
        (_ctx, _watch) = (ctx, ctx.Health);
        InitializeComponent();
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true; // Satıra basıp kaydırmak adayı taşımasın.
        Loaded += (_, _) =>
        {
            _watch.Changed -= Render;
            _watch.Changed += Render;
            Render();
        };
        Unloaded += (_, _) => _watch.Changed -= Render;
    }

    public event Action? TypingRequested;

    private List<string> Servers => _ctx.Settings.Tools.HealthServers;

    private int Level => _ctx.Settings.Tools.HealthDiskPercent;

    private void Render()
    {
        LevelChip.Content = $"Uyarı %{Level}";
        RefreshButton.IsEnabled = !_watch.IsBusy && Servers.Count > 0;
        EmptyText.Visibility = Servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Rows.Children.Clear();
        foreach (var server in Servers)
        {
            var reading = _watch.Board.Find(server);
            var row = new ToolRow(this, server == "localhost" ? "Bu bilgisayar" : server, "", HealthText.Status(reading), Dot(reading), false, 250,
                ToolRow.Button(this, "\uE711", "Kaldır", $"Sunucuyu kaldır: {server}", () =>
                {
                    Servers.Remove(server);
                    _ctx.Save();
                    _watch.Sync();
                    Render();
                }));
            row.View.ToolTip = reading?.Error ?? "Tıkla: diskler ve hizmetler";
            row.View.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _open = _open == server ? null : server;
                Render();
            };
            Rows.Children.Add(row.View);
            if (_open == server && reading is { Error: null }) Rows.Children.Add(Detail(reading));
        }
    }

    private string Dot(HealthReading? r) =>
        r is null ? ToolRow.Idle
        : r.Error is not null || r.Disks.Any(d => d.Used * 100 >= Level) ? ToolRow.Bad
        : r.Services.Count > 0 || r.Memory >= 0.9 ? ToolRow.Warn
        : ToolRow.Good;

    private StackPanel Detail(HealthReading r)
    {
        var panel = new StackPanel { Margin = new Thickness(26, 2, 8, 8) };
        void Bar(string name, double used, string text, bool bad)
        {
            var label = new TextBlock { Text = name, Width = 54, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
            var value = new TextBlock { Text = text, FontSize = 11.5, Margin = new Thickness(8, 0, 0, 0), MinWidth = 112, VerticalAlignment = VerticalAlignment.Center };
            value.SetResourceReference(TextBlock.ForegroundProperty, ToolRow.Muted);
            var meter = new Meter { Height = 6, Value = used, VerticalAlignment = VerticalAlignment.Center };
            meter.SetResourceReference(Meter.TrackProperty, "IslandTrack");
            meter.SetResourceReference(Meter.FillProperty, bad ? ToolRow.Bad : ToolRow.Good);
            DockPanel.SetDock(label, Dock.Left);
            DockPanel.SetDock(value, Dock.Right);
            panel.Children.Add(new DockPanel { Margin = new Thickness(0, 2, 0, 2), Children = { label, value, meter } });
        }
        foreach (var d in r.Disks) Bar(d.Name, d.Used, $"{HealthText.Percent(d.Used)} · {HealthText.Size(d.Free)} boş", d.Used * 100 >= Level);
        Bar("Bellek", r.Memory, $"{HealthText.Percent(r.Memory)} dolu", r.Memory >= 0.9);
        void Line(string text, string color)
        {
            var line = new TextBlock { Text = text, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            line.SetResourceReference(TextBlock.ForegroundProperty, color);
            panel.Children.Add(line);
        }
        if (r.Services.Count > 0) Line("Duran hizmetler: " + string.Join(", ", r.Services.Select(s => s.Title)), ToolRow.Warn);
        if (r.Started is { } started) Line(HealthText.Uptime(started, DateTimeOffset.Now), ToolRow.Muted);
        return panel;
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => _watch.CheckNow();

    private void OnLevel(object sender, RoutedEventArgs e)
    {
        var next = Array.FindIndex(HealthServers.Levels, l => l > Level);
        _ctx.Settings.Tools.HealthDiskPercent = HealthServers.Levels[Math.Max(next, 0)];
        _ctx.Save();
        Render();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(Input.Text)) return;
        e.Handled = true;
        if (!HealthServers.TryAdd(Servers, Input.Text, out var error))
        {
            Say(error);
            return;
        }
        Input.Clear();
        _ctx.Save();
        _watch.Sync();
        Render();
    }

    private void Say(string text)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, ToolRow.Warn);
        StatusText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Say("");
    }
}
