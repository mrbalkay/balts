# Uygulamayı gerçek Windows'ta açar, ekran görüntüsü alır ve çökme ya da hata günlüğü varsa başarısız olur.
# Var olan ayarların üzerine yazdığı için yalnızca CI'da çalışır.
param([string]$Exe, [string]$Out = "smoke")
$ErrorActionPreference = "Stop"
if (-not $env:CI) { throw "Bu betik ayarların üzerine yazar; yalnızca CI içindir." }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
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
[StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
[DllImport("user32.dll")] public static extern System.IntPtr WindowFromPoint(PT p);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(System.IntPtr h, System.Text.StringBuilder s, int n);
[DllImport("user32.dll")] public static extern System.IntPtr GetWindow(System.IntPtr h, uint c);
[DllImport("user32.dll")] public static extern int GetWindowLong(System.IntPtr h, int c);
public static string Order(uint me) { var sb = new System.Text.StringBuilder();
  EnumWindows((h, l) => { if (!IsWindowVisible(h)) return true; var c = new System.Text.StringBuilder(99); GetClassName(h, c, 99); uint p; GetWindowThreadProcessId(h, out p);
    var n = c.ToString(); RECT r; GetWindowRect(h, out r); if (r.R - r.L < 2) return true;
    sb.Append(p == me ? (r.B - r.T == 260 ? "ISLAND" : "w") : n).Append((GetWindowLong(h, -20) & 8) != 0 ? "^" : "").Append(p == me ? "(" + GetWindow(h, 4) + ")" : "[" + h + "]").Append(' '); return true; }, System.IntPtr.Zero);
  return sb.ToString(); }
public static uint PidAt(int x, int y) { uint p; GetWindowThreadProcessId(WindowFromPoint(new PT { X = x, Y = y }), out p); return p; }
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
   Shelf = @("C:\Windows\notepad.exe", "C:\yok\kayip.txt"); MoreNotes = @("İkinci sayfa")
   Widgets = @("Clock", "System", "Weather", "Notes", "Todo" | ForEach-Object { @{ Kind = $_; Visible = $true } })
} | ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 (Join-Path $data "settings.json")

# Bildirim izni: gerçek kullanımda bunu kullanıcı Windows ayarlarından verir.
$consent = "HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\userNotificationListener"
New-Item "$consent\NonPackaged" -Force | Out-Null
Set-ItemProperty $consent Value Allow; Set-ItemProperty "$consent\NonPackaged" Value Allow

# WinRT türleri yalnızca Windows PowerShell'de doğrudan kullanılabilir.
function Toast($title, $text, $app = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe') {
  $script = @"
[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom, ContentType = WindowsRuntime] | Out-Null
`$x = New-Object Windows.Data.Xml.Dom.XmlDocument
`$x.LoadXml('<toast><visual><binding template="ToastGeneric"><text>$title</text><text>$text</text></binding></visual></toast>')
[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('$app').Show((New-Object Windows.UI.Notifications.ToastNotification `$x))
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
# Uygulamanın pencerelerindeki bütün yazılar (ekran okuyucuların gördüğü).
function Texts {
  $c = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id
  $t = foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll("Children", $c)) {
    foreach ($e in $w.FindAll("Descendants", [System.Windows.Automation.Condition]::TrueCondition)) { $e.Current.Name } }
  $t -join "|"
}
function Key([byte[]]$keys) {
  foreach ($k in $keys) { [Smoke.Win]::keybd_event($k, 0, 0, [UIntPtr]::Zero) }
  foreach ($k in $keys[($keys.Count - 1)..0]) { [Smoke.Win]::keybd_event($k, 0, 2, [UIntPtr]::Zero) }
}
function MaxHeight($quarters) { $h = 0; foreach ($i in 1..$quarters) { Start-Sleep -Milliseconds 250; $h = [Math]::Max($h, (PillHeight)) }; $h }
function Tab($i) { Click ($mid - 172 + 46 * $i) 34; Start-Sleep -Milliseconds 600 }
function Away { [Smoke.Win]::SetCursorPos(200, 500) | Out-Null; Start-Sleep 1 }
# Widget gerçekten en üstte görünen pencere mi? (Duvar kâğıdının altında kalan da "görünür" sayılır.)
function OnTop($kind) {
  $w = (Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Widgets | Where-Object Kind -eq $kind
  [Smoke.Win]::PidAt([int]$w.X + 60, [int]$w.Y + 130) -eq $p.Id
}
function Widgets { @([Smoke.Win]::Titles($p.Id) | Where-Object { $_ -eq "Yüzer Ada Widget" }).Count }
function Island { @([Smoke.Win]::Titles($p.Id)) -contains "Yüzer Ada" }



function Z($n) { Write-Host "Z $n $(OnTop 'System'): $([Smoke.Win]::Order($p.Id))" }
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 9
Z basta
foreach ($i in 1..2) { Key 0x5B, 0x44; Start-Sleep 2; Z "bos$i" }
$o = Start-Process notepad -PassThru; Start-Sleep 4; Z "not"
foreach ($i in 1..2) { Key 0x5B, 0x44; Start-Sleep 2; Z "not$i" }
Get-Process notepad | Stop-Process; Start-Sleep 1; Z "notkapandi"
Stop-Process -Name explorer -Force; Start-Sleep 3
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
Start-Sleep 12; Z "gezgin"
foreach ($i in 1..3) { Key 0x5B, 0x44; Start-Sleep 2; Z "gezginsonra$i" }
