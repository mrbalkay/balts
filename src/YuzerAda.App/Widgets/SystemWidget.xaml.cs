using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.App.Services;
using YuzerAda.Core.Display;

namespace YuzerAda.App.Widgets;

public partial class SystemWidget : UserControl
{
    private readonly SystemStatsService _stats = new();
    private bool _reading;

    public SystemWidget()
    {
        InitializeComponent();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) =>
        {
            timer.Start();
            await RefreshAsync();
        };
        Unloaded += (_, _) => timer.Stop();
    }

    private async Task RefreshAsync()
    {
        if (_reading) return;
        _reading = true;
        try
        {
            var s = await Task.Run(_stats.Read);
            CpuChart.Push(s.Cpu);
            CpuText.Text = $"%{s.Cpu * 100:0}";
            Show(RamBar, RamText, s.Ram);
            Show(DiskBar, DiskText, s.Disk);
            DiskRow.ToolTip = s.Disks.Length > 0 ? s.Disks : null;
            BatteryRow.Visibility = s.Battery is null ? Visibility.Collapsed : Visibility.Visible;
            if (s.Battery is { } battery)
            {
                // Pilde azalan değer kötüdür; diğerlerinde artan.
                BatteryBar.GlideTo(battery);
                BatteryText.Text = (s.IsCharging ? "⚡" : "") + $"%{battery * 100:0}";
                BatteryBar.SetResourceReference(Meter.FillProperty, battery <= 0.2 && !s.IsCharging ? "DangerBrush" : "SystemBrush");
            }
            UptimeText.Text = Format.Uptime(TimeSpan.FromMilliseconds(Environment.TickCount64));
            DownText.Text = " " + Format.Speed(s.DownBytesPerSec);
            UpText.Text = " " + Format.Speed(s.UpBytesPerSec);
        }
        finally
        {
            _reading = false;
        }
    }

    private void OnTaskManager(object sender, RoutedEventArgs e) => AppLauncher.Open("taskmgr.exe");

    /// <summary>Dolmaya yaklaşan kaynak önce turuncu, sonra kırmızı görünür.</summary>
    private static void Show(Meter bar, TextBlock text, double value)
    {
        bar.GlideTo(value);
        bar.SetResourceReference(Meter.FillProperty, value >= 0.95 ? "DangerBrush" : value >= 0.85 ? "WarnBrush" : "SystemBrush");
        text.Text = $"%{value * 100:0}";
    }
}
