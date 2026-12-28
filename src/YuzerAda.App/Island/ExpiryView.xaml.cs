using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Display;
using YuzerAda.Core.Expiry;

namespace YuzerAda.App.Island;

/// <summary>SSL sertifikası ve alan adı süreleri.</summary>
public partial class ExpiryView : UserControl
{
    private readonly IslandContext _ctx;
    private readonly ExpiryWatch _watch;

    public ExpiryView(IslandContext ctx)
    {
        (_ctx, _watch) = (ctx, ctx.Expiry);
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

    public void Render()
    {
        var now = DateTimeOffset.Now;
        var targets = _watch.Targets;
        var levels = targets.Select(t => ExpiryRules.Level(_watch.Result(t), now)).ToList();
        var near = levels.Count(l => l is ExpiryLevel.Soon or ExpiryLevel.Bad);
        SummaryText.Text = targets.Count == 0 ? "İzlenen süre yok"
            : _watch.IsBusy ? "Denetleniyor…"
            : near > 0 ? $"{targets.Count} adresten {near} tanesinin süresi yaklaştı"
            : levels.Contains(ExpiryLevel.Unknown) ? $"{targets.Count} adres · bir kısmı öğrenilemedi"
            : $"{targets.Count} adres · yaklaşan bitiş yok";
        EmptyText.Visibility = targets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        Rows.Children.Clear();
        // En yakın biten en üstte.
        foreach (var target in targets.OrderBy(t => Nearest(_watch.Result(t)) ?? DateTimeOffset.MaxValue)) Rows.Children.Add(Row(target, now));
    }

    private static DateTimeOffset? Nearest(ExpiryResult? r) => new[] { r?.Certificate, r?.Domain }.Min();

    private Border Row(ExpiryTarget target, DateTimeOffset now)
    {
        var result = _watch.Result(target);
        var level = ExpiryRules.Level(result, now);
        var dot = level switch { ExpiryLevel.Good => ToolRow.Good, ExpiryLevel.Soon => ToolRow.Warn, ExpiryLevel.Bad => ToolRow.Bad, _ => ToolRow.Idle };
        var status = ExpiryRules.Status(result, now);
        Button[] buttons = target.IsAdded ? [ToolRow.Button(this, "\uE711", "Kaldır", $"Süreyi kaldır: {target.Name}", () => Remove(target))] : [];
        var row = new ToolRow(this, target.Name, "", status, dot, level is ExpiryLevel.Soon or ExpiryLevel.Bad, 235, buttons);
        string Date(DateTimeOffset at) => at.ToLocalTime().ToString("d MMMM yyyy", Format.Turkish);
        List<string> tip = [target.Name];
        if (result?.Certificate is { } certificate) tip.Add($"Sertifika bitişi: {Date(certificate)}");
        if (result?.Domain is { } domain) tip.Add($"{target.Domain} alan adı bitişi: {Date(domain)}");
        tip.Add(target.IsAdded ? "Tıkla: siteyi aç" : "Sunucular listesinden geliyor; yalnızca sertifikası izlenir. Alan adı için buraya da ekle.\nTıkla: siteyi aç");
        row.View.ToolTip = string.Join('\n', tip);
        row.View.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            WebConsole.OpenDirectly($"https://{target.Name}");
        };
        return row.View;
    }

    private void Remove(ExpiryTarget target)
    {
        _ctx.Settings.Tools.Expiries.RemoveAll(e => e == target.Name);
        _ctx.Save();
        _watch.CheckNow(); // Kaldırılan adresin adada bekleyen haberi de geri çekilsin.
        Render();
    }

    private void OnCheckNow(object sender, RoutedEventArgs e) => _watch.CheckNow();

    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(Input.Text)) return;
        e.Handled = true;
        if (!ExpiryTargets.TryAdd(_ctx.Settings.Tools.Expiries, Input.Text, out var error))
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        Input.Clear();
        _ctx.Save();
        _watch.CheckNow();
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ErrorText.Visibility = Visibility.Collapsed;
    }
}
