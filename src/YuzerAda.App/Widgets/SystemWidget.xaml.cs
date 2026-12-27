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
            Show(CpuBar, CpuText, s.Cpu);
            Show(RamBar, RamText, s.Ram);
            Show(DiskBar, DiskText, s.Disk);
            DiskRow.ToolTip = s.Disks.Length > 0 ? s.Disks : null;
            BatteryRow.Visibility = s.Battery is null ? Visibility.Collapsed : Visibility.Visible;
            if (s.Battery is { } battery)
            {
                Show(BatteryBar, BatteryText, battery);
                if (s.IsCharging) BatteryText.Text = "⚡" + BatteryText.Text;
            }
            UptimeText.Text = Format.Uptime(TimeSpan.FromMilliseconds(Environment.TickCount64));
            DownText.Text = "↓ " + Format.Speed(s.DownBytesPerSec);
            UpText.Text = "↑ " + Format.Speed(s.UpBytesPerSec);
        }
        finally
        {
            _reading = false;
        }
    }

    private void OnTaskManager(object sender, RoutedEventArgs e) => AppLauncher.Open("taskmgr.exe");

    private static void Show(ProgressBar bar, TextBlock text, double value)
    {
        bar.Value = value;
        text.Text = $"%{value * 100:0}";
    }
}
