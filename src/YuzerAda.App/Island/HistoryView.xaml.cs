using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using YuzerAda.App.Services;
using YuzerAda.Core.Display;
using YuzerAda.Core.Monitoring;

namespace YuzerAda.App.Island;

/// <summary>İzlenen bir sunucunun son 30 günü: erişim yüzdeleri, saat ve gün şeritleri, kesintiler.</summary>
public partial class HistoryView : UserControl
{
    private const int MaxLines = 50;

    private readonly IslandContext _ctx;
    private readonly string _name;
    private readonly string _address;
    private long _shown;

    public HistoryView(IslandContext ctx, string name, string address)
    {
        (_ctx, _name, _address) = (ctx, name, address);
        InitializeComponent();
        MouseLeftButtonDown += (_, e) => e.Handled = e.OriginalSource is not ScrollViewer;
        Title.Text = name;
        Title.ToolTip = address;
        Loaded += (_, _) =>
        {
            ctx.Servers.Changed -= OnChanged;
            ctx.Servers.Changed += OnChanged;
            Render();
        };
        Unloaded += (_, _) => ctx.Servers.Changed -= OnChanged;
    }

    public event Action? Closed;

    /// <summary>Kayıt penceresi açılıyor; fare adanın dışına çıkınca ada kapanmasın.</summary>
    public event Action? DialogOpened;

    private void OnChanged()
    {
        // Yoklamalar 10 saniyede bir gelebilir; şeritler dakikada bir yenilense yeter.
        if (Environment.TickCount64 - _shown > 55_000) Render();
    }

    private void Render()
    {
        _shown = Environment.TickCount64;
        var (log, now) = (_ctx.Servers.History, DateTimeOffset.UtcNow);
        Totals.Children.Clear();
        foreach (var (title, days) in new[] { ("24 saat", 1), ("7 gün", 7), ("30 gün", 30) })
            Total(UptimeText.Percent(log.Summary(_address, TimeSpan.FromDays(days), now).Uptime), title);
        Total(log.Summary(_address, TimeSpan.FromDays(1), now).Latency is { } latency ? MonitorText.Latency(latency) : "—", "ort. yanıt");

        Strip(Hours, log.Slices(_address, 24, 1, now), "dd.MM HH:mm");
        Strip(Days, log.Slices(_address, 30, 24, now), "dd.MM HH:mm 'sonrası 24 saat'");

        Outages.Children.Clear();
        var outages = log.Outages(_address);
        Line(outages.Count == 0 ? "Kayıtlı kesinti yok. Yalnızca Yüzer Ada açıkken geçen süre sayılır." : $"Kesintiler ({outages.Count})", ToolRow.Muted);
        foreach (var outage in outages.Take(MaxLines)) Line(UptimeText.Line(outage, now, TimeZoneInfo.Local), outage.End is null ? ToolRow.Bad : "IslandText");
    }

    private void Total(string value, string title)
    {
        var caption = new TextBlock { Text = title, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
        caption.SetResourceReference(TextBlock.ForegroundProperty, ToolRow.Muted);
        Totals.Children.Add(new StackPanel
        {
            Children = { new TextBlock { Text = value, FontSize = 16, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }, caption },
        });
    }

    private static void Strip(System.Windows.Controls.Primitives.UniformGrid strip, IReadOnlyList<UptimeHour> slices, string format)
    {
        strip.Children.Clear();
        foreach (var s in slices)
        {
            var all = s.Ok + s.Failed;
            var bar = new Border
            {
                CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 2, 0),
                ToolTip = s.Start.ToLocalTime().ToString(format, Format.Turkish) + "\n" + (all == 0 ? "İzlenmedi"
                    : $"{UptimeText.Percent((double)s.Ok / all)} erişilebilir" + (s.Ok == 0 ? "" : $"\nOrtalama {MonitorText.Latency(TimeSpan.FromMilliseconds((double)s.TotalMs / s.Ok))}, en uzun {MonitorText.Latency(TimeSpan.FromMilliseconds(s.MaxMs))}")),
            };
            // Tek kayıp yoklama turuncu, dilimin yirmide birini aşan kayıp kırmızıdır.
            bar.SetResourceReference(BackgroundProperty, all == 0 ? "IslandFill" : s.Failed == 0 ? ToolRow.Good : s.Failed * 20 > all ? ToolRow.Bad : ToolRow.Warn);
            strip.Children.Add(bar);
        }
    }

    private void Line(string text, string color)
    {
        var line = new TextBlock { Text = text, FontSize = 12, Margin = new Thickness(2, 0, 4, 4), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = text };
        line.SetResourceReference(TextBlock.ForegroundProperty, color);
        Outages.Children.Add(line);
    }

    private void OnBack(object sender, RoutedEventArgs e) => Closed?.Invoke();

    private void OnReport(object sender, RoutedEventArgs e)
    {
        DialogOpened?.Invoke();
        var dialog = new SaveFileDialog { Title = "Erişim raporunu kaydet", FileName = $"Sunucu erişim raporu {DateTime.Now:yyyy-MM-dd}.html", Filter = "Web sayfası (*.html)|*.html" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var targets = _ctx.Settings.Tools.Monitors.Select(m => (string.IsNullOrWhiteSpace(m.Name) ? m.Address : m.Name, m.Address)).ToList();
            File.WriteAllText(dialog.FileName, UptimeText.Report(_ctx.Servers.History, targets, DateTimeOffset.UtcNow, TimeZoneInfo.Local), Encoding.UTF8);
            AppLauncher.Open(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Rapor kaydedilemedi", ex);
            MessageBox.Show($"Rapor kaydedilemedi.\n\n{ex.Message}", "Yüzer Ada", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
