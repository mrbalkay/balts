# Uygulamayı gerçek Windows'ta açar, ekran görüntüsü alır ve çökme ya da hata günlüğü varsa başarısız olur.
# Var olan ayarların üzerine yazdığı için yalnızca CI'da çalışır.
param([string]$Exe, [string]$Out = "smoke")
$ErrorActionPreference = "Stop"
if (-not $env:CI) { throw "Bu betik ayarların üzerine yazar; yalnızca CI içindir." }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Smoke -Name Win -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, System.UIntPtr extra);
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern System.IntPtr FindWindow(System.IntPtr c, string t);
[DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr h, out RECT r);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, ref RECT r, uint f);
public static int WorkTop() { var r = new RECT(); SystemParametersInfo(0x30, 0, ref r, 0); return r.T; }
[StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cbSize; public System.IntPtr hWnd; public uint msg, edge; public RECT rc; public System.IntPtr lParam; }
[DllImport("shell32.dll")] public static extern System.UIntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
public static void Bar(uint m, System.IntPtr h, int w, int height) {
  var d = new APPBARDATA { hWnd = h, msg = 0x8001, edge = 1, rc = new RECT { R = w, B = height } };
  d.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); SHAppBarMessage(m, ref d); }
[DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr h);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr h, out uint pid);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(System.IntPtr h, System.Text.StringBuilder s, int n);
public delegate bool Cb(System.IntPtr h, System.IntPtr l);
[DllImport("user32.dll")] public static extern bool EnumWindows(Cb cb, System.IntPtr l);
public static string[] Titles(uint pid) {
  var r = new System.Collections.Generic.List<string>();
  EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p);
    if (p == pid && IsWindowVisible(h)) { var s = new System.Text.StringBuilder(99); GetWindowText(h, s, 99); if (s.Length > 0) r.Add(s.ToString()); }
    return true; }, System.IntPtr.Zero);
  return r.ToArray(); }
'@
[Smoke.Win]::SetProcessDPIAware() | Out-Null
$data = Join-Path $env:LOCALAPPDATA "YuzerAda"
New-Item -ItemType Directory -Force $data | Out-Null
@{ Theme = "Dark"; Opacity = 0.9; Notes = "Süt al`nİlaçları unutma: çğıöşü"
   City = "İstanbul, Türkiye"; Latitude = 41.01; Longitude = 28.97
   Widgets = @("Clock", "System", "Weather", "Notes" | ForEach-Object { @{ Kind = $_; Visible = $true } })
} | ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 (Join-Path $data "settings.json")

# Bildirim izni: gerçek kullanımda bunu kullanıcı Windows ayarlarından verir.
$consent = "HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\userNotificationListener"
New-Item "$consent\NonPackaged" -Force | Out-Null
Set-ItemProperty $consent Value Allow; Set-ItemProperty "$consent\NonPackaged" Value Allow

# WinRT türleri yalnızca Windows PowerShell'de doğrudan kullanılabilir.
function Toast($title, $text) {
  $script = @"
[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom, ContentType = WindowsRuntime] | Out-Null
`$x = New-Object Windows.Data.Xml.Dom.XmlDocument
`$x.LoadXml('<toast><visual><binding template="ToastGeneric"><text>$title</text><text>$text</text></binding></visual></toast>')
[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe').Show((New-Object Windows.UI.Notifications.ToastNotification `$x))
"@
  powershell -NoProfile -EncodedCommand ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script)))
}
function PillHeight {
  # Üst ortadan aşağı doğru siyah pikselleri sayar.
  $bmp = New-Object System.Drawing.Bitmap 1, 170
  $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($mid - 85, 0, 0, 0, $bmp.Size)
  $n = 0; foreach ($y in 0..169) { $c = $bmp.GetPixel(0, $y); if ($c.R + $c.G + $c.B -eq 0) { $n++ } }
  $g.Dispose(); $bmp.Dispose(); $n
}
Toast "Eski bildirim" "Açılıştan önce geldi"

$script:p = Start-Process $Exe -PassThru
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$mid = [int]($screen.Width / 2)
$failures = @()

function Shot($name) {
  $bmp = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen(0, 0, 0, 0, $bmp.Size)
  $bmp.Save((Join-Path $Out "$name.png"))
  $g.Dispose(); $bmp.Dispose()
}
function Click($x, $y) {
  [Smoke.Win]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 400
  [Smoke.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [Smoke.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
  Start-Sleep -Milliseconds 400
}
function Check($name, $ok) {
  Write-Host ("{0}: {1}" -f $name, $(if ($ok) { "OK" } else { "HATA" }))
  if (-not $ok) { $script:failures += $name }
}
function Widgets { @([Smoke.Win]::Titles($p.Id) | Where-Object { $_ -eq "Yüzer Ada Widget" }).Count }
function Island { @([Smoke.Win]::Titles($p.Id)) -contains "Yüzer Ada" }

(New-Object -ComObject Shell.Application).MinimizeAll()
Start-Sleep 10
Check "açık kalıyor" (-not $p.HasExited)
Check "ada görünüyor" (Island)
Check "dört widget görünüyor" ((Widgets) -eq 4)
Shot "1-ilk"
Check "eski bildirim gösterilmiyor" ((PillHeight) -lt 40)

# CI makinesinde Rahatsız Etmeyin açık gelir: önce gösterilmediğini, kapatınca gösterildiğini denetle.
function QuietMode {
  powershell -NoProfile -Command '[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null; "$([Windows.UI.Notifications.ToastNotificationManager]::GetDefault().NotificationMode)"'
}
Write-Host "bildirim kipi: $(QuietMode)"
if ((QuietMode) -ne "Unrestricted") {
  Toast "Sessiz bildirim" "Rahatsız Etmeyin açık"
  $h = 0; foreach ($i in 1..16) { Start-Sleep -Milliseconds 250; $h = [Math]::Max($h, (PillHeight)) }
  Check "Rahatsız Etmeyin açıkken gösterilmiyor" ($h -lt 40)

  Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
  foreach ($k in @(@(0x5B, 0), @(0x4E, 0), @(0x4E, 2), @(0x5B, 2))) { [Smoke.Win]::keybd_event($k[0], 0, $k[1], [UIntPtr]::Zero) }
  Start-Sleep 3
  Shot "1a-bildirim-merkezi"
  $all = [System.Windows.Automation.AutomationElement]::RootElement.FindAll("Children", [System.Windows.Automation.Condition]::TrueCondition)
  foreach ($w in $all) {
    if ($w.Current.ClassName -notmatch "CoreWindow|XamlExplorerHost|ControlCenter|ApplicationFrame|TopLevelWindow") { continue }
    foreach ($b in $w.FindAll("Descendants", (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)))) {
      Write-Host "düğme: [$($w.Current.ClassName)] $($b.Current.Name) / $($b.Current.AutomationId)"
      if ("$($b.Current.Name) $($b.Current.AutomationId)" -match "disturb|quiet") {
        $t = $null
        if ($b.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$t)) { $t.Toggle() }
        elseif ($b.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$t)) { $t.Invoke() }
      }
    }
  }
  Start-Sleep 1
  foreach ($k in @(0, 2)) { [Smoke.Win]::keybd_event(0x1B, 0, $k, [UIntPtr]::Zero) }
  Start-Sleep 2
  Write-Host "bildirim kipi: $(QuietMode)"
}

Toast "Ayşe Yılmaz" "Toplantı notları: çok uzun bir konu satırı adanın dışına taşmadan kısalmalı"
$h = 0; foreach ($i in 1..16) { Start-Sleep -Milliseconds 250; $h = PillHeight; if ($h -gt 40) { break } }
Start-Sleep -Milliseconds 400
Shot "1b-bildirim"
Check "yeni bildirim adada görünüyor" ($h -gt 40)
Start-Sleep 7
Check "bildirim sonra kapanıyor" ((PillHeight) -lt 40)

$before = (Get-Process -Id $p.Id).TotalProcessorTime.TotalSeconds
Start-Sleep 15
$proc = Get-Process -Id $p.Id
$cpu = 100 * ($proc.TotalProcessorTime.TotalSeconds - $before) / 15
Write-Host ("boşta: tek çekirdeğin %{0:0.0}'i, {1:0} MB" -f $cpu, ($proc.WorkingSet64 / 1MB))
Check "boşta CPU düşük" ($cpu -lt 5)

[Smoke.Win]::SetCursorPos($mid, 25) | Out-Null; Start-Sleep 1
Shot "2-genis"
Click ($mid - 120) 127
Shot "3-zamanlayici-genis"
[Smoke.Win]::SetCursorPos(200, 500) | Out-Null; Start-Sleep 1
Shot "4-zamanlayici-dar"

# Üst kenara 60 piksellik bir araç çubuğu kaydet (üstteki görev çubuğu gibi): ada altına inmeli, sonra dönmeli.
function IslandTop { $r = New-Object Smoke.Win+RECT; [Smoke.Win]::GetWindowRect([Smoke.Win]::FindWindow([IntPtr]::Zero, "Yüzer Ada"), [ref]$r) | Out-Null; $r.T }
$barForm = New-Object System.Windows.Forms.Form
[Smoke.Win]::Bar(0, $barForm.Handle, $screen.Width, 60); [Smoke.Win]::Bar(3, $barForm.Handle, $screen.Width, 60); Start-Sleep 2
Write-Host "çalışma alanı üstü: $([Smoke.Win]::WorkTop()), ada üstü: $(IslandTop)"
Check "deney geçerli: çalışma alanı değişti" ([Smoke.Win]::WorkTop() -eq 60)
Check "çalışma alanı değişince ada taşınıyor" ((IslandTop) -eq 60)
[Smoke.Win]::Bar(1, $barForm.Handle, 0, 0); Start-Sleep 2
Check "çalışma alanı dönünce ada dönüyor" ((IslandTop) -eq 0)
$barForm.Dispose()

# Kenarlıksız, ekranı kaplayan pencere: ada gizlenmeli, kapanınca dönmeli.
$full = Start-Process powershell -PassThru -ArgumentList '-NoProfile', '-Command', @'
Add-Type -AssemblyName System.Windows.Forms
$f = New-Object System.Windows.Forms.Form; $f.FormBorderStyle = 'None'; $f.WindowState = 'Maximized'; $f.TopMost = $true
$t = New-Object System.Windows.Forms.Timer; $t.Interval = 8000; $t.add_Tick({ $f.Close() }); $t.Start()
[void]$f.ShowDialog()
'@
Start-Sleep 6
Shot "5-tam-ekran"
Check "tam ekranda ada gizleniyor" (-not (Island))
$full.WaitForExit(20000) | Out-Null
Start-Sleep 2
Check "tam ekran bitince ada dönüyor" (Island)

# Saat widget'ını sol kenara yakın bırak: 12 piksele oturmalı ve kaydedilmeli.
[Smoke.Win]::SetCursorPos($screen.Width - 60, 40) | Out-Null; Start-Sleep -Milliseconds 300
[Smoke.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
foreach ($i in 1..20) {
  [Smoke.Win]::SetCursorPos([int](($screen.Width - 60) - $i * ($screen.Width - 272) / 20), 40 + $i * 10) | Out-Null
  Start-Sleep -Milliseconds 30
}
[Smoke.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep 1
Shot "6a-suruklenen"
$clock = (Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Widgets | Where-Object Kind -eq "Clock"
Write-Host "saat konumu: $($clock.X), $($clock.Y)"
Check "sürüklenen widget kenara oturuyor" ($clock.X -eq 12)

# Win+D; denetimin anlamlı olması için açık bir pencerenin gizlendiği de görülmeli.
$other = Start-Process notepad -PassThru; Start-Sleep 4
Shot "6b-win-d-once"
foreach ($k in @(@(0x5B, 0), @(0x44, 0), @(0x44, 2), @(0x5B, 2))) { [Smoke.Win]::keybd_event($k[0], 0, $k[1], [UIntPtr]::Zero) }
Start-Sleep 3
Shot "6-masaustunu-goster"
Check "masaüstünü göster sonrası widget'lar" ((Widgets) -eq 4)

Stop-Process -Name explorer -Force
Start-Sleep 3
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
Start-Sleep 12
Shot "7-gezgin-yeniden"
Check "Gezgin yeniden başlayınca widget'lar" ((Widgets) -eq 4)
Check "sonunda hâlâ açık" (-not $p.HasExited)

if (-not $p.HasExited) { Stop-Process -Id $p.Id }
Copy-Item (Join-Path $data "settings.json") $Out
$log = Join-Path $data "error.log"
if (Test-Path $log) { Get-Content $log; Copy-Item $log $Out; Check "hata günlüğü boş" $false }
if ($failures) { throw "Başarısız: $($failures -join ', ')" }
