using System.Windows.Threading;
using Microsoft.Win32;
using YuzerAda.App.Interop;
using YuzerAda.Core.Island;

namespace YuzerAda.App.Services;

public sealed class PowerService : IDisposable
{
    private const byte NoBattery = 128;
    private const byte Unknown = 255;

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly PowerAlertTracker _tracker = new();
    private readonly DispatcherTimer _timer;

    public event Action<IslandAlert>? Alert;

    public PowerService() =>
        _timer = new DispatcherTimer(TimeSpan.FromMinutes(1), DispatcherPriority.Background, (_, _) => Check(), _dispatcher) { IsEnabled = false };

    public void Start()
    {
        Check();
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _timer.Start();
    }

    public void Dispose()
    {
        _timer.Stop();
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e) => _dispatcher.BeginInvoke(Check);

    private void Check()
    {
        if (!NativeMethods.GetSystemPowerStatus(out var s)) return;
        if (s.BatteryFlag == Unknown || (s.BatteryFlag & NoBattery) != 0 || s.ACLineStatus == Unknown) return;
        int? percent = s.BatteryLifePercent == Unknown ? null : s.BatteryLifePercent;
        if (_tracker.Update(s.ACLineStatus == 1, percent) is { } alert) Alert?.Invoke(alert);
    }
}
