using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using YuzerAda.App.Interop;

namespace YuzerAda.App.Services;

/// <summary>Oranlar 0..1 arasıdır.</summary>
public record SystemStats(double Cpu, double Ram, double Disk, double DownBytesPerSec, double UpBytesPerSec,
    double? Battery, bool IsCharging, string Disks);

/// <summary>İşlemci ve ağ değerleri iki okuma arasındaki farktır; ilk okumada sıfırdır.</summary>
public sealed class SystemStatsService
{
    private (long Idle, long Total)? _cpu;
    private (long Down, long Up, long At)? _net;

    public SystemStats Read()
    {
        var (down, up) = ReadNetwork();
        var hasPower = NativeMethods.GetSystemPowerStatus(out var power);
        // 128: pil yok, 255: bilinmiyor.
        double? battery = hasPower && power.BatteryFlag < 128 && power.BatteryLifePercent <= 100 ? power.BatteryLifePercent / 100.0 : null;
        return new SystemStats(ReadCpu(), ReadRam(), ReadDisk(), down, up, battery, power.ACLineStatus == 1, DescribeDisks());
    }

    private double ReadCpu()
    {
        if (!NativeMethods.GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        // Çekirdek süresi boşta geçen süreyi de içerir.
        var now = (Idle: idle, Total: kernel + user);
        var previous = _cpu;
        _cpu = now;
        if (previous is not { } p || now.Total <= p.Total) return 0;
        return Math.Clamp(1 - (double)(now.Idle - p.Idle) / (now.Total - p.Total), 0, 1);
    }

    private static double ReadRam()
    {
        var status = new NativeMethods.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<NativeMethods.MEMORYSTATUSEX>() };
        return NativeMethods.GlobalMemoryStatusEx(ref status) ? status.dwMemoryLoad / 100.0 : 0;
    }

    private static double ReadDisk()
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            return 1 - (double)drive.TotalFreeSpace / drive.TotalSize;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static string DescribeDisks()
    {
        List<string> lines = [];
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
        {
            try
            {
                lines.Add($"{drive.Name}  {drive.TotalFreeSpace / 1e9:0} GB boş / {drive.TotalSize / 1e9:0} GB");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Kilitli veya çıkarılmış disk atlanır.
            }
        }
        return string.Join('\n', lines);
    }

    private (double Down, double Up) ReadNetwork()
    {
        long down = 0, up = 0;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                // Ağ geçidi olmayan sanal bağdaştırıcılar aynı trafiği iki kez saydırır.
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.GetIPProperties().GatewayAddresses.Count == 0) continue;
                var s = nic.GetIPStatistics();
                down += s.BytesReceived;
                up += s.BytesSent;
            }
        }
        catch (NetworkInformationException)
        {
            return (0, 0);
        }
        var now = (Down: down, Up: up, At: Stopwatch.GetTimestamp());
        var previous = _net;
        _net = now;
        if (previous is not { } p) return (0, 0);
        var seconds = Stopwatch.GetElapsedTime(p.At, now.At).TotalSeconds;
        // Bağdaştırıcı değişince sayaç geriye gidebilir.
        return (Math.Max(0, now.Down - p.Down) / seconds, Math.Max(0, now.Up - p.Up) / seconds);
    }
}
