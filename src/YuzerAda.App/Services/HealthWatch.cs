using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Threading;
using YuzerAda.Core.Health;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>
/// Windows sunucularının disk, bellek ve hizmetlerini on dakikada bir uzaktan okur (WinRM). Oturum açmış kullanıcının
/// yetkisi kullanılır; parola sorulmaz ve saklanmaz. Sunucuda hiçbir şey değiştirilmez.
/// </summary>
public sealed class HealthWatch : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Sunucu adları betiğe yazılmaz, ortam değişkeninden okunur. "localhost" WinRM istemez.
    /// Tetikleyiciyle başlayan hizmetler işi olmayınca durur; bunlar sorun sayılmaz.
    /// İşini bitirince kendi duran bilinen hizmetler ve her oturumda yeniden adlandırılan kullanıcı hizmetleri (OneSyncSvc_4f3a2) de sayılmaz.
    /// </summary>
    private const string Script = """
        $ProgressPreference='SilentlyContinue'; $ErrorActionPreference='SilentlyContinue'
        [Console]::OutputEncoding=New-Object Text.UTF8Encoding $false
        $names=@($env:YUZERADA_SERVERS -split ',' | Where-Object { $_ }); $remote=@($names | Where-Object { $_ -ne 'localhost' })
        $quiet='^(gupdate|gupdatem|edgeupdate|edgeupdatem|GoogleUpdater.*|MapsBroker|BITS|sppsvc|RemoteRegistry|clr_optimization_.*|TrustedInstaller|WbioSrvc|tiledatamodelsvc|ShellHWDetection|.*_[0-9a-f]{4,8})$'
        $sessions=@(); $problems=@(); $result=@()
        if ($names -contains 'localhost') { $sessions+=New-CimSession -OperationTimeoutSec 20 }
        if ($remote.Count) { $sessions+=New-CimSession -ComputerName $remote -OperationTimeoutSec 20 -ErrorVariable +problems }
        foreach ($p in $problems) { if ($p.OriginInfo) { $result+=@{ name=[string]$p.OriginInfo.PSComputerName; error=[string]$p.FullyQualifiedErrorId+' '+$p.CategoryInfo.Category+' '+$p.Exception.Message } } }
        foreach ($s in $sessions) {
          if (-not $s) { continue }
          $n=[string]$s.ComputerName
          try {
            $os=Get-CimInstance -CimSession $s Win32_OperatingSystem -ErrorAction Stop
            $disks=@(Get-CimInstance -CimSession $s Win32_LogicalDisk -Filter 'DriveType=3' -ErrorAction Stop | ForEach-Object { @{ name=$_.DeviceID; size=$_.Size; free=$_.FreeSpace } })
            $stopped=@(Get-CimInstance -CimSession $s Win32_Service -Filter 'StartMode=''Auto'' and State=''Stopped''' -ErrorAction Stop | Where-Object { $_.Name -notmatch $quiet } | Where-Object {
              $k=Invoke-CimMethod -CimSession $s -Namespace root/default -ClassName StdRegProv -MethodName EnumKey -Arguments @{ hDefKey=[uint32]2147483650; sSubKeyName='SYSTEM\CurrentControlSet\Services\'+$_.Name }
              $k.sNames -notcontains 'TriggerInfo' } | ForEach-Object { @{ name=$_.Name; title=$_.DisplayName } })
            $result+=@{ name=$n; memTotal=$os.TotalVisibleMemorySize; memFree=$os.FreePhysicalMemory; started=$os.LastBootUpTime.ToUniversalTime().ToString('o'); disks=$disks; services=$stopped }
          } catch { $result+=@{ name=$n; error=[string]$_.FullyQualifiedErrorId+' '+$_.Exception.Message } }
        }
        $sessions | Remove-CimSession
        ConvertTo-Json -Compress -Depth 5 @{ servers=$result }
        """;

    private readonly ToolSettings _settings;
    private readonly Action _save;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly CancellationTokenSource _stop = new();
    private bool _again, _disposed;

    public HealthWatch(ToolSettings settings, Action save)
    {
        (_settings, _save) = (settings, save);
        _timer.Tick += (_, _) => CheckNow();
    }

    public HealthBoard Board { get; } = new();

    public bool IsBusy { get; private set; }

    public event Action? Changed;

    public event Action<string, string>? Alert;

    public void Start() => _timer.Start();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _stop.Cancel();
        _stop.Dispose();
    }

    /// <summary>Liste değişti: çıkarılan unutulur, eklenen hemen okunur.</summary>
    public void Sync()
    {
        Board.Keep(_settings.HealthServers, _settings.HealthAlerts);
        CheckNow();
    }

    public async void CheckNow()
    {
        _again = true;
        if (IsBusy || _disposed) return;
        IsBusy = true;
        _timer.Interval = Interval;
        try
        {
            while (_again && !_disposed)
            {
                _again = false;
                var servers = _settings.HealthServers.ToArray();
                if (servers.Length == 0) break;
                Changed?.Invoke();
                var stop = _stop.Token;
                var output = await Task.Run(() => ReadAsync(servers, stop));
                if (_disposed) return;
                // Okuma sürerken listeden çıkarılan sunucu geri gelmesin.
                var readings = HealthParser.Parse(output, servers).Where(r => _settings.HealthServers.Contains(r.Server, StringComparer.OrdinalIgnoreCase)).ToList();
                var before = _settings.HealthAlerts.ToList();
                foreach (var (title, detail) in Board.Update(readings, _settings.HealthDiskPercent, _settings.HealthAlerts)) Alert?.Invoke(title, detail);
                if (!before.SequenceEqual(_settings.HealthAlerts)) _save();
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor.
        }
        catch (Exception e)
        {
            Log.Error("Sunucu sağlığı okunamadı", e);
        }
        finally
        {
            IsBusy = false;
            if (!_disposed) Changed?.Invoke();
        }
    }

    private static async Task<string> ReadAsync(string[] servers, CancellationToken stop)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", Script },
        };
        info.Environment["YUZERADA_SERVERS"] = string.Join(',', servers);
        // Uygulama PowerShell 7 içinden başlatıldıysa onun modülleri Windows PowerShell'e geçmesin.
        info.Environment.Remove("PSModulePath");
        using var process = Process.Start(info)!;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(Longest);
        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return output;
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            stop.ThrowIfCancellationRequested();
            return ""; // Süre doldu; sunucular "yanıt vermedi" görünür.
        }
    }
}
