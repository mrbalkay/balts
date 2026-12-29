# Uygulamayı gerçek Windows'ta açar, ekran görüntüsü alır ve çökme ya da hata günlüğü varsa başarısız olur.
# Var olan ayarların üzerine yazdığı için yalnızca CI'da çalışır.
param([string]$Exe, [string]$Out = "smoke", [int]$Part = 1)
$ErrorActionPreference = "Stop"
if (-not $env:CI) { throw "Bu betik ayarların üzerine yazar; yalnızca CI içindir." }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Smoke -Name Win -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(System.IntPtr h, int id, uint mods, uint key);
[DllImport("user32.dll")] public static extern bool UnregisterHotKey(System.IntPtr h, int id);
public static string TryKey(System.IntPtr h, uint mods, uint key) { var ok = RegisterHotKey(h, 77, mods, key); var e = Marshal.GetLastWin32Error(); if (ok) UnregisterHotKey(h, 77); return ok ? "boş" : "dolu " + e; }
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, System.UIntPtr extra);
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern System.IntPtr FindWindow(System.IntPtr c, string t);
[DllImport("user32.dll")] public static extern bool PostMessage(System.IntPtr h, uint m, System.IntPtr w, System.IntPtr l);
[DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr h, out RECT r);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, ref RECT r, uint f);
[DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] public static extern bool SetParameter(uint a, uint b, System.IntPtr v, uint f);
public static int WorkTop() { var r = new RECT(); SystemParametersInfo(0x30, 0, ref r, 0); return r.T; }
[StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cbSize; public System.IntPtr hWnd; public uint msg, edge; public RECT rc; public System.IntPtr lParam; }
[DllImport("shell32.dll")] public static extern System.UIntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
public static void Bar(uint m, System.IntPtr h, int w, int height) {
  var d = new APPBARDATA { hWnd = h, msg = 0x8001, edge = 1, rc = new RECT { R = w, B = height } };
  d.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); SHAppBarMessage(m, ref d); }
[StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
[DllImport("user32.dll")] public static extern System.IntPtr WindowFromPoint(PT p);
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
$settings = @{ Theme = "Dark"; Opacity = 0.9; Notes = "Süt al`nİlaçları unutma: çğıöşü"
   City = "İstanbul, Türkiye"; Latitude = 41.01; Longitude = 28.97
   Shelf = @("C:\Windows\notepad.exe", "C:\yok\kayip.txt"); MoreNotes = @("İkinci sayfa"); Island = @{ PomodoroWork = 1; PomodoroBreak = 2 }; Apps = @(@{ Name = "Not Defteri"; Target = "C:\Windows\notepad.exe" })
   Widgets = @("Clock", "System", "Weather", "Notes", "Todo" | ForEach-Object { @{ Kind = $_; Visible = $true } })
   Tools = @{ EventAlerts = "Off" } # Makinenin gerçek hizmet hataları denetimlerin arasına girmesin; 5. bölüm açık dener.
}
if ($Part -eq 4) {
  # Araçlar denemesi: yerelde bir web sunucusu izlenir; ping, kapı ve site olarak üç ayrı yoldan.
  $site = Join-Path $env:TEMP "yuzerada-site"; New-Item -ItemType Directory -Force $site | Out-Null
  function StartSite { Start-Process python -PassThru -WindowStyle Hidden -RedirectStandardError (Join-Path $site "istek-$([guid]::NewGuid()).txt") -ArgumentList "-m", "http.server", "8765", "--bind", "127.0.0.1", "--directory", $site }
  $web = StartSite; Start-Sleep 2
  $settings.Tools = @{ EventAlerts = "Off"; MonitorIntervalSeconds = 10
    Monitors = @(@{ Name = "Yerel"; Address = "127.0.0.1" }, @{ Name = "Site"; Address = "http://127.0.0.1:8765/" }, @{ Name = "Kapi"; Address = "127.0.0.1:8765" })
    Commands = @(@{ Name = "Deneme Defteri"; Target = "C:\Windows\notepad.exe"; Arguments = ""; Admin = $false })
    Hotkeys = @{ "tab:tools" = "Ctrl+Alt+T" } }
}
if ($Part -eq 5) {
  $settings.Tools = @{ Expiries = @("github.com", "google.com.tr"); Services = @("Spooler") }
}
if ($Part -eq 7) {
  $settings.Focus = @{ (Get-Date).ToString("yyyy-MM-dd") = @{ Rounds = 2; Minutes = 50 } }
  # Paletin varsayılan tuşunu başka bir program tutsun.
  $holder = Start-Process powershell -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "hold-hotkey.ps1")
  Start-Sleep 5
}
if ($Part -eq 8) {
  # Uzaktan yönetim: sunucuların yaptığı gibi açılır; aynı makineye hem yerel yoldan hem WinRM ile bağlanılır.
  powershell -NoProfile -Command "Enable-PSRemoting -Force -SkipNetworkProfileCheck" | Out-Null
  $settings.Tools = @{ EventAlerts = "Off"; MonitorIntervalSeconds = 10; HealthDiskPercent = 95
    Monitors = @(@{ Name = "Yerel"; Address = "127.0.0.1" }, @{ Name = "Kapali"; Address = "127.0.0.1:9" })
    HealthServers = @("localhost", $env:COMPUTERNAME, "yok-boyle-sunucu") }
  $settings.Updates = @{ Check = $false } # Haber denemenin ortasında çıkmasın; güncelleme en sonda elle başlatılır.
  # Uygulama kendi klasöründen çalışır; güncelleme yayını yereldedir ve dosyası bir bayt farklıdır.
  $home8 = Join-Path $env:TEMP "ada8"; $feed = Join-Path $env:TEMP "yayin8"; New-Item -ItemType Directory -Force $home8, $feed | Out-Null
  Copy-Item $Exe "$home8\YuzerAda.exe"; Copy-Item $Exe "$feed\YuzerAda.exe"; [IO.File]::AppendAllText("$feed\YuzerAda.exe", "x"); $Exe = "$home8\YuzerAda.exe"
  $newHash = (Get-FileHash "$feed\YuzerAda.exe").Hash.ToLower()
  @{ tag_name = "v99.0.0"; draft = $false; prerelease = $false; body = "Deneme yayını"; assets = @(@{ name = "YuzerAda.exe"; size = (Get-Item "$feed\YuzerAda.exe").Length
    digest = "sha256:$newHash"; browser_download_url = "http://127.0.0.1:8799/YuzerAda.exe" }) } | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8NoBOM "$feed\latest.json"
  $server = Start-Process python -PassThru -WindowStyle Hidden -RedirectStandardError "$feed\istek.txt" -ArgumentList "-m", "http.server", "8799", "--bind", "127.0.0.1", "--directory", $feed
  $env:YUZERADA_UPDATE_TEST = "http://127.0.0.1:8799/latest.json"
  # PrintScreen'i başka bir program (Greenshot gibi) tutsun.
  $holder = Start-Process powershell -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "hold-hotkey.ps1"), "-Mods", "0", "-Vk", "44", "-Ready", "$feed\tutuldu.txt"
  foreach ($i in 1..40) { if (Test-Path "$feed\tutuldu.txt") { break }; Start-Sleep 1 }; Start-Sleep 1; $held = Get-Content "$feed\tutuldu.txt"; Start-Sleep 1
  $probe = (New-Object System.Windows.Forms.Form).Handle; $bare = [Smoke.Win]::TryKey($probe, 0x4000, 0x2C); Write-Host "PrintScreen tutuldu: $held; yalın: $bare, yinelemesiz olmadan: $([Smoke.Win]::TryKey($probe, 0, 0x2C)), Shift: $([Smoke.Win]::TryKey($probe, 0x4004, 0x2C)), Ctrl: $([Smoke.Win]::TryKey($probe, 0x4002, 0x2C))"
}
if ($Part -eq 9) {
  # Active Directory yerine aynı arayüzü konuşan yerel bir dizin (AD LDS) kurulur; içinde bir kilitli, bir etkin hesap durur.
  $settings.Tools = @{ EventAlerts = "Off"; DirectoryServer = "localhost:3890" }; $settings.Updates = @{ Check = $false }
  Install-WindowsFeature ADLDS | Out-Null
  $answer = Join-Path $env:TEMP "adlds.txt"
  @("[ADAMInstall]", "InstallType=Unique", "InstanceName=ada", "LocalLDAPPortToListenOn=3890", "LocalSSLPortToListenOn=3891", 'NewApplicationPartitionToCreate="CN=deneme,DC=local"',
    'DataFilesPath=C:\adlds\data', 'LogFilesPath=C:\adlds\data', 'ImportLDIFFiles="MS-User.LDF"') | Set-Content -Encoding ascii $answer
  # Kapılar, Windows'un programlara rastgele dağıttığı aralığın (49152+) dışında olmalı.
  foreach ($try in 1..2) {
    Write-Host "3890 ve 3891 kapılarını tutan: $(@(Get-NetTCPConnection -LocalPort 3890, 3891 -ErrorAction SilentlyContinue).Count)"
    $setup = Start-Process "$env:windir\ADAM\adaminstall.exe" "/answer:$answer" -PassThru; if (-not $setup.WaitForExit(180000)) { Stop-Process -Id $setup.Id }
    Write-Host "AD LDS kurulumu: $($setup.ExitCode)"; if ($setup.ExitCode -eq 0) { break }
    Get-Content "$env:windir\debug\adamsetup.log" -ErrorAction SilentlyContinue | Select-String "error|fail|in use|invalid|message" | Select-Object -Last 15 | ForEach-Object { Write-Host $_ }; Start-Sleep 10
  }
  if ($setup.ExitCode -ne 0) { throw "deneme dizini kurulamadı: $($setup.ExitCode)" }
  net accounts /lockoutthreshold:3 | Out-Null
  # Dizin nesneleri Windows PowerShell'de kurulur; [ADSI] orada sorunsuzdur.
  $prepare = Join-Path $env:TEMP "adlds.ps1"
  @'
$ErrorActionPreference = "Stop"; $safe = [DirectoryServices.AuthenticationTypes]"Secure,Signing,Sealing,ServerBind"
function Open($dn) { $e = New-Object DirectoryServices.DirectoryEntry "LDAP://localhost:3890/$dn"; $e.AuthenticationType = $safe; $e } # $null verilse PowerShell onu boş ada çevirir, anonim bağlanılır.
$name = [string](Open "RootDSE").Properties["dsServiceName"].Value; "hizmet: $name"
$service = Open $name; $service.Properties["msDS-DefaultNamingContext"].Value = "CN=deneme,DC=local"; $service.CommitChanges()
Restart-Service ADAM_ada; Start-Sleep 3; "varsayılan bölüm: $((Open "RootDSE").Properties["defaultNamingContext"].Value)"
# AD LDS kullanıcısında oturum adı yoktur; gerçek AD'deki tanımıyla eklenir.
$schema = [string](Open "RootDSE").Properties["schemaNamingContext"].Value
function Known($name) { $s = New-Object DirectoryServices.DirectorySearcher (Open $schema), "(lDAPDisplayName=$name)"; [bool]$s.FindOne() }
function Reload { $r = Open "RootDSE"; $r.Put("schemaUpdateNow", 1); $r.SetInfo() }
"bilinen: " + ((@("sAMAccountName", "displayName", "department", "lockoutTime", "pwdLastSet", "msDS-UserAccountDisabled", "msDS-User-Account-Control-Computed", "userAccountControl") | ForEach-Object { "$_=$(Known $_)" }) -join ", ")
if (-not (Known "sAMAccountName")) {
  $n = (Open $schema).Children.Add("CN=SAM-Account-Name", "attributeSchema"); $n.Properties["attributeID"].Value = "1.2.840.113556.1.4.221"; $n.Properties["attributeSyntax"].Value = "2.5.5.12"
  $n.Properties["oMSyntax"].Value = 64; $n.Properties["isSingleValued"].Value = $true; $n.Properties["lDAPDisplayName"].Value = "sAMAccountName"; $n.CommitChanges(); Reload }
$class = Open "CN=User,$schema"; try { [void]$class.Properties["mayContain"].Add("sAMAccountName"); $class.CommitChanges(); Reload } catch { "sınıfa eklenemedi: $_" }
$root = Open "CN=deneme,DC=local"
foreach ($u in @("ayilmaz", "Ayşe Yılmaz", "Muhasebe"), @("mdemir", "Mehmet Demir", "Satış")) {
  $e = $root.Children.Add("CN=$($u[1])", "user"); $e.Properties["sAMAccountName"].Value = $u[0]; $e.Properties["displayName"].Value = $u[1]; $e.Properties["department"].Value = $u[2]
  $e.Properties["userPrincipalName"].Value = "$($u[0])@deneme.local"; $e.CommitChanges()
  $e.Properties["unicodePwd"].Value = [Text.Encoding]::Unicode.GetBytes('"Eski!Parola2026"'); $e.CommitChanges(); $e.Properties["msDS-UserAccountDisabled"].Value = $false; $e.CommitChanges() }
foreach ($i in 1..5) { try { (New-Object DirectoryServices.DirectoryEntry "LDAP://localhost:3890/CN=deneme,DC=local", "CN=Ayşe Yılmaz,CN=deneme,DC=local", "yanlis$i", "ServerBind").RefreshCache() } catch { } }
$a = Open "CN=Ayşe Yılmaz,CN=deneme,DC=local"; $a.RefreshCache(@("lockoutTime", "msDS-User-Account-Control-Computed")); "kilit: $($a.Properties['lockoutTime'].Count), hesap: $($a.Properties['msDS-User-Account-Control-Computed'].Value)"
'@ | Set-Content -Encoding utf8BOM $prepare
  powershell -NoProfile -ExecutionPolicy Bypass -File $prepare
}
if ($Part -eq 10) {
  $settings.Updates = @{ Check = $false }
  # Türkçe tanıma dili Windows Update'ten iner; inmezse kurulu dille denenir.
  $ocr = Start-Job { powershell -NoProfile -Command "Get-WindowsCapability -Online -Name 'Language.OCR*tr-TR*' | Add-WindowsCapability -Online | Out-Null" }
  $done = Wait-Job $ocr -Timeout 540
  $ocrState = powershell -NoProfile -Command "[void][Windows.Media.Ocr.OcrEngine, Windows.Foundation, ContentType = WindowsRuntime]; ([Windows.Media.Ocr.OcrEngine]::AvailableRecognizerLanguages | ForEach-Object LanguageTag) -join ' '"
  Write-Host "metin tanıma dilleri: $ocrState (indirme bitti: $([bool]$done))"
}
$settings | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 (Join-Path $data "settings.json")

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
# Adanın üst satırındaki siyah genişlik: gizli 0, dar ada ~60, mesaj ve açık görünüm 290'dan fazla.
function PillWidth {
  $bmp = New-Object System.Drawing.Bitmap 620, 1
  $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($mid - 310, 13, 0, 0, $bmp.Size)
  $n = 0; foreach ($x in 0..619) { $c = $bmp.GetPixel($x, 0); if ($c.R + $c.G + $c.B -eq 0) { $n++ } }
  $g.Dispose(); $bmp.Dispose(); $n
}
# Tek satırlık adanın hemen altındaki sırada kaç ayrı canlı renk var (6 renk dilimi).
function Hues {
  $bmp = New-Object System.Drawing.Bitmap 320, 1; $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($mid - 160, 47, 0, 0, $bmp.Size); $g.Dispose()
  $bins = @{}; foreach ($x in 0..319) { $c = $bmp.GetPixel($x, 0); $max = [Math]::Max($c.R, [Math]::Max($c.G, $c.B)); $min = [Math]::Min($c.R, [Math]::Min($c.G, $c.B))
    if ($max -gt 110 -and ($max - $min) -gt 0.4 * $max) { $bins[[int][Math]::Floor($c.GetHue() / 60)]++ } }
  $bmp.Dispose(); @($bins.Values | Where-Object { $_ -ge 6 }).Count
}
# Sunucularda Windows'un hareketleri kapalı gelir; kullanıcının bilgisayarındaki gibi açılır (SPI_SETCLIENTAREAANIMATION).
Add-Type -AssemblyName PresentationFramework; Write-Host "Windows hareketleri: $([System.Windows.SystemParameters]::ClientAreaAnimation)"
[Smoke.Win]::SetParameter(0x1043, 0, [IntPtr]1, 2) | Out-Null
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
function Pixel($x, $y) {
  $bmp = New-Object System.Drawing.Bitmap 1, 1
  $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size); $c = $bmp.GetPixel(0, 0)
  $g.Dispose(); $bmp.Dispose(); "#{0:X2}{1:X2}{2:X2}" -f $c.R, $c.G, $c.B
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
function PressButton($name) {
  $c = New-Object System.Windows.Automation.AndCondition (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id), (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $name)
  $b = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst("Descendants", $c)
  if (-not $b) { Write-Host "düğme yok: $name"; return }
  $q = $b.Current.BoundingRectangle; Click ([int]($q.X + $q.Width / 2)) ([int]($q.Y + $q.Height / 2))
}
function MaxWidth($quarters) { $h = 0; foreach ($i in 1..$quarters) { Start-Sleep -Milliseconds 250; $h = [Math]::Max($h, (PillWidth)) }; $h }
# Bildirimin adaya ulaşması makineye göre değişir; önce gelmesi, sonra kapanması beklenir (5 sn durur).
function MessageClosed($arrival = 12) {
  $w = [Diagnostics.Stopwatch]::StartNew(); while ((PillWidth) -le 200 -and $w.Elapsed.TotalSeconds -lt $arrival) { Start-Sleep -Milliseconds 200 }; $came = $w.Elapsed.TotalSeconds
  while ((PillWidth) -gt 200 -and $w.Elapsed.TotalSeconds -lt $came + 9) { Start-Sleep -Milliseconds 200 }
  $end = $w.Elapsed.TotalSeconds; Start-Sleep 1; Write-Host ("ileti: {0:0.0} sn'de geldi, {1:0.0} sn'de kapandı" -f $came, $end); ($arrival -eq 0 -or $came -lt $arrival) -and $end -lt $came + 9
}
function Tab($i) { Click ($mid - 176 + 35 * $i) 33; Start-Sleep -Milliseconds 600 }
function Hover { [Smoke.Win]::SetCursorPos($mid, 20) | Out-Null; Start-Sleep 1 }
function Away { [Smoke.Win]::SetCursorPos(200, 500) | Out-Null; Start-Sleep 1 }
# Widget gerçekten en üstte görünen pencere mi? (Duvar kâğıdının altında kalan da "görünür" sayılır.)
function OnTop($kind) {
  $w = (Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Widgets | Where-Object Kind -eq $kind
  [Smoke.Win]::PidAt([int]$w.X + 60, [int]$w.Y + 130) -eq $p.Id
}
function Widgets { @([Smoke.Win]::Titles($p.Id) | Where-Object { $_ -eq "Yüzer Ada Widget" }).Count }
function Island { @([Smoke.Win]::Titles($p.Id)) -contains "Yüzer Ada" }

(New-Object -ComObject Shell.Application).MinimizeAll()
$firstTexts = ""
if ($Part -eq 7) { foreach ($i in 1..20) { Start-Sleep -Milliseconds 500; $firstTexts += Texts; if ($firstTexts -match "Komut paletinin yeni tuşu") { Shot "0-kisayol"; break } }
  Click $mid 26; Start-Sleep 3; $hotkeysOpen = @([Smoke.Win]::Titles($p.Id)) -contains "Kısayol tuşları"; Shot "0b-kisayollar"
  Key 0x12, 0x73; Away } # Alt+F4
Start-Sleep 10
Check "açık kalıyor" (-not $p.HasExited)
Check "ada görünüyor" (Island)
Check "beş widget görünüyor" ((Widgets) -eq 5)
Shot "1-ilk"
if ($Part -ne 8) { Check "eski bildirim gösterilmiyor" ((PillWidth) -lt 230) } # 8. bölümde kısayol haberi durur.

# CI makinesinde Rahatsız Etmeyin açık gelir: önce gösterilmediğini, kapatınca gösterildiğini denetle.
function QuietMode {
  powershell -NoProfile -Command '[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null; "$([Windows.UI.Notifications.ToastNotificationManager]::GetDefault().NotificationMode)"'
}
Write-Host "bildirim kipi: $(QuietMode)"
if ($Part -notin 3, 5, 6, 7, 8, 9, 10 -and (QuietMode) -ne "Unrestricted") {
  Toast "Sessiz bildirim" "Rahatsız Etmeyin açık"
  $h = 0; foreach ($i in 1..16) { Start-Sleep -Milliseconds 250; $h = [Math]::Max($h, (PillWidth)) }
  Check "Rahatsız Etmeyin açıkken gösterilmiyor" ($h -lt 230)

  # Win+N bildirim merkezini, Rahatsız Etmeyin düğmesi seçili olarak açar. Yavaş makinede tuş erken gidebilir; yeniden denenir.
  foreach ($try in 1..3) {
    foreach ($k in @(@(0x5B, 0), @(0x4E, 0), @(0x4E, 2), @(0x5B, 2))) { [Smoke.Win]::keybd_event($k[0], 0, $k[1], [UIntPtr]::Zero) }
    Start-Sleep (1 + 2 * $try)
    Shot "1a-bildirim-merkezi"
    foreach ($k in @(0, 2)) { [Smoke.Win]::keybd_event(0x20, 0, $k, [UIntPtr]::Zero) }
    Start-Sleep 1
    foreach ($k in @(0, 2)) { [Smoke.Win]::keybd_event(0x1B, 0, $k, [UIntPtr]::Zero) }
    Start-Sleep 2
    if ((QuietMode) -eq "Unrestricted") { break }
  }
  Check "deney geçerli: Rahatsız Etmeyin kapandı" ((QuietMode) -eq "Unrestricted")
}

if ($Part -eq 1) {

$calm = Hues
Toast "Ayşe Yılmaz" "Toplantı notları: çok uzun bir konu satırı adanın dışına taşmadan kısalmalı"
$h = 0; foreach ($i in 1..16) { Start-Sleep -Milliseconds 250; $h = PillWidth; if ($h -gt 270) { break } }
$hues = @(foreach ($i in 1..12) { Hues; if ($i % 2) { Shot "1b-gokkusagi-$i" }; Start-Sleep -Milliseconds 150 })
Shot "1b-bildirim"; Write-Host "gökkuşağı renkleri: önce $calm, parlarken $($hues -join ' ')"
Check "bildirim gelince gökkuşağı parlıyor" ((($hues | Measure-Object -Maximum).Maximum) -ge 4)
Check "yeni bildirim adada görünüyor" ($h -gt 270)
Start-Sleep 7
Check "bildirim sonra kapanıyor" ((PillWidth) -lt 230)
Check "gökkuşağı sönüyor" ((Hues) -le $calm)

$before = (Get-Process -Id $p.Id).TotalProcessorTime.TotalSeconds
Start-Sleep 15
$proc = Get-Process -Id $p.Id
$cpu = 100 * ($proc.TotalProcessorTime.TotalSeconds - $before) / 15
Write-Host ("boşta: tek çekirdeğin %{0:0.0}'i, {1:0} MB" -f $cpu, ($proc.WorkingSet64 / 1MB))
Check "boşta CPU düşük" ($cpu -lt 5)

# Adı Windows'a kayıtlı olmayan uygulamanın bildirimi de görünmeli (0.1'de atlanıyordu).
Toast "Kayıtsız Posta" "Yeni e-posta" "Kayitsiz.Posta"
Check "kayıtsız uygulamanın bildirimi görünüyor" ((MaxWidth 16) -gt 270)
Check "bildirim süresinde kapanıyor" (MessageClosed 0) # Geldiği az önce görüldü.

[Smoke.Win]::SetCursorPos($mid, 25) | Out-Null; Start-Sleep 1
$t = Texts; Shot "2a-bildirimler"
Check "yeni bildirim varken bildirimler sekmesi açılıyor" ($t -match "Kayıtsız Posta" -and $t -match "Ayşe Yılmaz")
$all = [System.Windows.Automation.AutomationElement]::RootElement
$button = $all.FindFirst("Descendants", (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), "Denetle"))
if ($button) { $b = $button.Current.BoundingRectangle; Click ([int]($b.X + $b.Width / 2)) ([int]($b.Y + $b.Height / 2)) }
Start-Sleep 7
Shot "2b-denetle"
Check "denetleme çalıştığını söylüyor" ((Texts) -match "Ada çalışıyor")

Set-Clipboard "Panodan gelen metin"; Start-Sleep 1
Tab 3; Shot "2c-pano"
Check "kopyalanan metin panoda" ((Texts) -match "Panodan gelen metin")
Tab 2; $t = Texts; Shot "2d-raf"
Check "raf dosyaları listeliyor" ($t -match "notepad.exe" -and $t -match "bulunamadı")
Away
[Smoke.Win]::SetCursorPos($mid, 25) | Out-Null; Start-Sleep 1
Shot "2-genis"
PressButton "5"
Shot "3-zamanlayici-genis"
Away
Start-Sleep 1; Shot "4-zamanlayici-dar"
$w = PillWidth; Write-Host "dar genişlik: $w"
# Dar adada iki süre yazar: saat ve geri sayım. Geri sayım saniyede bir değişir.
$t1 = [regex]::Matches((Texts), "\d+:\d\d") | ForEach-Object Value; Start-Sleep 2; $t2 = [regex]::Matches((Texts), "\d+:\d\d") | ForEach-Object Value
Write-Host "dar ada: $t1 -> $t2"
Check "zamanlayıcı başladı" (@($t1).Count -ge 2 -and "$t1" -ne "$t2")
Check "ada içeriği kadar dar" ($w -gt 30 -and $w -lt 130)
[Smoke.Win]::SetCursorPos($mid, 20) | Out-Null; Start-Sleep 1
PressButton "+3"; Start-Sleep 1; $t = Texts; Shot "4b-sure-ekle"
Check "+3 dakika ekleniyor" ($t -match "0?7:\d\d")

# Pomodoro: 1 dk çalışma, 2 dk mola. Çalışma bitince mola kendiliğinden başlamalı, iptal edilene kadar dönmeli.
PressButton "İptal"; PressButton "Pomodoro"; Start-Sleep 1
PressButton "Çalışmayı artır"; PressButton "Çalışmayı azalt"
Shot "4c-pomodoro-ayar"
PressButton "Başlat"; Start-Sleep 1; $t = Texts; Shot "4d-pomodoro"
Check "Pomodoro birinci turla başlıyor" ($t -match "1\. tur")
Away; Start-Sleep 61
Shot "4e-mola-dar"
[Smoke.Win]::SetCursorPos($mid, 20) | Out-Null; Start-Sleep 1; $t = Texts; Shot "4f-mola"
Check "çalışma bitince mola kendiliğinden başlıyor" ($t -match "Mola")
PressButton "Sıradaki"; Start-Sleep 1
Check "evre atlanınca ikinci tur başlıyor" ((Texts) -match "2\. tur")
PressButton "İptal"; Start-Sleep 1; $t = Texts
Check "iptal döngüyü bitiriyor" (-not ($t -match "Mola|\. tur"))
Away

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
Check "sürüklenen widget kenara oturuyor" ($clock.X -ge 12 -and $clock.X -le 16)

# Win+D; denetimin anlamlı olması için açık bir pencerenin gizlendiği de görülmeli.
$other = Start-Process notepad -PassThru; Start-Sleep 4
Shot "6b-win-d-once"
foreach ($k in @(@(0x5B, 0), @(0x44, 0), @(0x44, 2), @(0x5B, 2))) { [Smoke.Win]::keybd_event($k[0], 0, $k[1], [UIntPtr]::Zero) }
Start-Sleep 3
Shot "6-masaustunu-goster"
Check "masaüstünü göster sonrası widget'lar" ((Widgets) -eq 5 -and (OnTop "System"))
Key 0x5B, 0x44; Start-Sleep 3
Shot "6c-ikinci-win-d"
Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process; Start-Sleep 2
Check "ikinci Win+D sonrası widget'lar" (OnTop "System")
Key 0x5B, 0x44; Start-Sleep 2; Key 0x5B, 0x44; Start-Sleep 2
Check "boş masaüstünde Win+D sonrası widget'lar" (OnTop "System")

Stop-Process -Name explorer -Force
Start-Sleep 3
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
Start-Sleep 12
Shot "7-gezgin-yeniden"
Check "Gezgin yeniden başlayınca widget'lar" ((Widgets) -eq 5 -and (OnTop "System"))
Check "sonunda hâlâ açık" (-not $p.HasExited)

Check "PrintScreen tuşları boşsa varsayılanlar kalıyor" (-not ((Get-Content -Raw (Join-Path $data "settings.json")) -match "shot:region"))
}
elseif ($Part -eq 2) {
# Gerçek Chrome bildirimi: site izni ilkeyle verilir, sayfa bildirimi kendisi gönderir.
$chrome = @("$env:ProgramFiles\Google\Chrome\Application\chrome.exe", "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
$web = Join-Path $env:TEMP "chrome-deneme"; New-Item -ItemType Directory -Force "$web\site" | Out-Null
"<meta charset=utf-8><script>setTimeout(() => new Notification('Chrome mesajı', { body: 'Siteden gelen bildirim' }), 4000)</script>" | Set-Content -Encoding utf8 "$web\site\index.html"
New-Item "HKLM:\SOFTWARE\Policies\Google\Chrome" -Force | Out-Null
Set-ItemProperty "HKLM:\SOFTWARE\Policies\Google\Chrome" DefaultNotificationsSetting 1 -Type DWord
$server = Start-Process python -PassThru -WindowStyle Hidden -ArgumentList "-m", "http.server", "8123", "--bind", "127.0.0.1", "--directory", "$web\site"
Start-Sleep 2
Start-Process $chrome -ArgumentList "--no-first-run", "--no-default-browser-check", "--user-data-dir=$web\profil", "--window-position=0,300", "--window-size=500,350", "http://localhost:8123/"
$seen = ""; foreach ($i in 1..60) { Start-Sleep -Milliseconds 500; if ((PillWidth) -gt 270) { Start-Sleep -Milliseconds 400; $seen = Texts; break } }
Shot "8-chrome"
Write-Host "chrome: $seen"
Check "Chrome bildirimi adada görünüyor" ($seen -match "Chrome mesajı")
Get-Process chrome -ErrorAction SilentlyContinue | Stop-Process -Force
Stop-Process -Id $server.Id; Start-Sleep 7

# Dosyayı başka bir pencereden adaya sürükle.
"deneme" | Set-Content (Join-Path $env:TEMP "surukle.txt")
$source = Start-Process powershell -PassThru -ArgumentList '-NoProfile', '-STA', '-Command', @'
Add-Type -AssemblyName System.Windows.Forms
$f = New-Object System.Windows.Forms.Form; $f.StartPosition = 'Manual'; $f.Left = 60; $f.Top = 420; $f.Width = 200; $f.Height = 150; $f.TopMost = $true
$f.add_MouseDown({ [void]$f.DoDragDrop((New-Object System.Windows.Forms.DataObject 'FileDrop', ([string[]]@($env:TEMP + '\surukle.txt'))), 'Copy') })
$t = New-Object System.Windows.Forms.Timer; $t.Interval = 14000; $t.add_Tick({ $f.Close() }); $t.Start()
[void]$f.ShowDialog()
'@
Start-Sleep 6
[Smoke.Win]::SetCursorPos(160, 520) | Out-Null; Start-Sleep -Milliseconds 300
[Smoke.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 300
foreach ($i in 1..20) { [Smoke.Win]::SetCursorPos([int](160 + $i * ($mid - 160) / 20), [int](520 - $i * 24.7)) | Out-Null; Start-Sleep -Milliseconds 60 }
Start-Sleep 1
Shot "8a-surukleniyor"
[Smoke.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep 1
Shot "8b-birakildi"
foreach ($i in 1..6) { $t = Texts; if ($t -match "surukle.txt") { break }; Start-Sleep 1 }; Check "adaya bırakılan dosya rafta" ($t -match "surukle.txt")
$source.WaitForExit(15000) | Out-Null
Away

# Yapılacaklar: yaz, zamanı gelince ada tıklanana kadar hatırlatsın.
$todo = (Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Widgets | Where-Object Kind -eq "Todo"
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 2
Click ([int]$todo.X + 100) ([int]$todo.Y + 55)
[System.Windows.Forms.SendKeys]::SendWait("deneme isi 1 dk sonra{ENTER}"); Start-Sleep 1
Shot "9a-yapilacak"
$item = @((Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Todos)[0]
Check "iş eklendi, zamanı ayrıldı" ($item.Text -eq "deneme isi" -and $item.HasTime)
Away; Start-Sleep 75
Shot "9b-hatirlatma"
Check "hatırlatma tıklanana kadar duruyor" ((PillWidth) -gt 270)
Click $mid 35; Away
Check "hatırlatma tıklayınca kapanıyor" ((PillWidth) -lt 230)

# Otomatik gizlenme: ayarı değiştirip yeniden aç.
Stop-Process -Id $p.Id; Start-Sleep 2
$file = Join-Path $data "settings.json"
$s = Get-Content -Raw -Encoding utf8 $file | ConvertFrom-Json
$s.Island.AutoHide = "Always"; $s.Island.Hotkey = $true; $s.WidgetScale = 1.25; $s.Theme = "Light"
$s | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 $file
$script:p = Start-Process $Exe -PassThru
Start-Sleep 10
Shot "10a-gizli"
Check "otomatik gizleniyor" ((PillWidth) -eq 0)
[Smoke.Win]::SetCursorPos($mid, 1) | Out-Null; Start-Sleep 1
Check "fare üst kenarda: görünüyor" ((PillWidth) -gt 30)
Away; Start-Sleep 4
Check "fare gidince yeniden gizleniyor" ((PillWidth) -eq 0)
Key 0x14; $h = MaxWidth 6; Shot "10b-capslock"; Key 0x14
Check "Caps Lock uyarısı gizliyken de çıkıyor" ($h -gt 30)
Start-Sleep 6
Toast "Gizliyken gelen" "ada kendiliğinden çıkmalı" "Kayitsiz.Posta"
Check "gizliyken bildirim gelince çıkıyor" ((MaxWidth 16) -gt 270)
Start-Sleep 9
Check "bildirimden sonra gizleniyor" ((PillWidth) -eq 0)
Key 0x11, 0x10, 0x20; Start-Sleep 1
Shot "10c-kisayol"
Check "kısayol adayı açıyor" ((Texts) -match "Gizliyken gelen")
Start-Sleep 11
Check "kısayoldan sonra kapanıp gizleniyor" ((PillWidth) -eq 0)

# Bildirime tıklayınca gönderen uygulama açılmalı ve bildirim listeden silinmeli.
Toast "Tıklanacak" "Uygulamayı aç"; Check "tıklanacak bildirim gelip kapanıyor" (MessageClosed)
[Smoke.Win]::SetCursorPos($mid, 1) | Out-Null; Start-Sleep 1
[Smoke.Win]::SetCursorPos($mid, 25) | Out-Null; Start-Sleep 1
$shells = @(Get-Process powershell -ErrorAction SilentlyContinue).Count
Click ($mid - 100) 108; Start-Sleep 3
Shot "10d-tiklanan"
Check "bildirime tıklayınca uygulama açılıyor" (@(Get-Process powershell -ErrorAction SilentlyContinue).Count -gt $shells)
Check "açılan bildirim listeden siliniyor" (-not ((Texts) -match "Tıklanacak"))
Check "ikinci çalıştırma açık" (-not $p.HasExited)
}
elseif ($Part -eq 3) {
# Sahte Outlook: kayıtlı ama Windows bildirimi yollamayan bir posta programı. Rahatsız Etmeyin açık bırakılır.
$dir = Join-Path $env:TEMP "outlook"; New-Item -ItemType Directory -Force $dir | Out-Null
$key = "HKCU:\Software\Classes\Outlook.Application\CLSID"
New-Item $key -Force | Out-Null; Set-Item $key "{0006F03A-0000-0000-C000-000000000046}"
"10|Eski Gönderen|Eski konu" | Set-Content -Encoding utf8 "$dir\mails.txt"
$fake = Start-Process powershell -PassThru -WindowStyle Hidden -RedirectStandardOutput "$dir\out.txt" -RedirectStandardError "$dir\err.txt" -ArgumentList "-NoProfile", "-MTA", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "fake-outlook.ps1"), "-Dir", $dir
Start-Sleep 14
Get-Content "$dir\out.txt", "$dir\err.txt"
Check "Outlook'taki eski e-posta gösterilmiyor" ((PillWidth) -lt 230)
"11|Zeynep Kaya|Aralık ayı teklif dosyası`n10|Eski Gönderen|Eski konu" | Set-Content -Encoding utf8 "$dir\mails.txt"
$watch = [Diagnostics.Stopwatch]::StartNew(); $trace = @()
$h = 0; foreach ($i in 1..32) { Start-Sleep -Milliseconds 250; $h = PillWidth; $trace += "$($watch.ElapsedMilliseconds):$h"; if ($h -gt 270) { break } }
Write-Host "e-posta genişliği (ms:piksel): $($trace -join ' ')"
Start-Sleep -Milliseconds 400
$t = Texts; Shot "11a-outlook"
Check "Outlook e-postası adada tek satırda" ($h -gt 270 -and $t -match "Zeynep Kaya" -and $t -match "Aralık ayı teklif dosyası")
Click $mid 28; Start-Sleep 3
Check "tıklayınca e-posta Outlook'ta açılıyor" ((Get-Content "$dir\opened.txt" -ErrorAction SilentlyContinue) -eq "hesap1/11")
Away
"12|Çok Uzun Adlı Bir Gönderen Kişi ve Şirketi A.Ş.|Çok uzun bir konu satırı: toplantı notları, bütçe tablosu ve imza bekleyen sözleşmeler hakkında`n11|Zeynep Kaya|Aralık" | Set-Content -Encoding utf8 "$dir\mails.txt"
$h = MaxWidth 24; Shot "11b-uzun"
Check "uzun konu adayı taşırmıyor" ($h -gt 500)
Start-Sleep 7
[Smoke.Win]::SetCursorPos($mid, 25) | Out-Null; Start-Sleep 1
Check "e-posta bildirimler sekmesinde" ((Texts) -match "Çok Uzun Adlı")

# Uygulama kısayolu ekle ve aç.
Tab 4
$add = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst("Descendants", (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), "+ Ekle"))
$b = $add.Current.BoundingRectangle; Click ([int]($b.X + $b.Width / 2)) ([int]($b.Y + $b.Height / 2)); Start-Sleep 5
Shot "12a-uygulama-sec"
[System.Windows.Forms.SendKeys]::SendWait("character"); Start-Sleep 1
Shot "12b-ara"
[System.Windows.Forms.SendKeys]::SendWait("{ENTER}"); Start-Sleep 1
Away
[Smoke.Win]::SetCursorPos($mid, 25) | Out-Null; Start-Sleep 1
Tab 4; Start-Sleep 1
Shot "12c-kisayollar"
$apps = @((Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Apps)
Write-Host ($apps | ConvertTo-Json -Compress)
Check "seçilen uygulama eklendi" ($apps.Count -eq 2 -and $apps[1].Name -match "Character")
Click ($mid - 162) 120; Start-Sleep 4
Check "kısayol uygulamayı açıyor" ([bool](Get-Process notepad -ErrorAction SilentlyContinue))
Click ($mid - 100) 120; Start-Sleep 4
Check "Başlat menüsü kısayolu açılıyor" ([bool](Get-Process charmap -ErrorAction SilentlyContinue))
Stop-Process -Id $fake.Id
Get-Process notepad, charmap -ErrorAction SilentlyContinue | Stop-Process
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 2

# Widget'ı adaya bırak, içinde yazı yaz, sonra yeniden masaüstüne çıkar.
function Drag($x1, $y1, $x2, $y2) {
  [Smoke.Win]::SetCursorPos($x1, $y1) | Out-Null; Start-Sleep -Milliseconds 400
  [Smoke.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 200
  foreach ($i in 1..24) { [Smoke.Win]::SetCursorPos([int]($x1 + $i * ($x2 - $x1) / 24), [int]($y1 + $i * ($y2 - $y1) / 24)) | Out-Null; Start-Sleep -Milliseconds 40 }
}
function Drop { Start-Sleep -Milliseconds 150; [Smoke.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep 1 }
function Own($kind) { (Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Widgets | Where-Object Kind -eq $kind }
# CI makinesinin disk belleği uyarısı widget'ların üstünü kapatabiliyor.
foreach ($i in 1..3) { foreach ($title in "System Properties", "Performance Options") {
  $w = [Smoke.Win]::FindWindow([IntPtr]::Zero, $title); if ($w -ne [IntPtr]::Zero) { [Smoke.Win]::PostMessage($w, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null } }; Start-Sleep 1 }
$n = Own "Notes"
Drag ([int]$n.X + 40) ([int]$n.Y + 16) $mid 20
Shot "13a-adaya-birak"
Drop; Away
Check "widget adaya giriyor" ((Widgets) -eq 4 -and -not (Own "Notes").Visible)
[Smoke.Win]::SetCursorPos($mid, 20) | Out-Null; Start-Sleep 1
Tab 5; Start-Sleep 1
Shot "13b-ada-notlar"
Check "not adada görünüyor" ((Texts) -match "Notlar")
Click ($mid + 80) 150
[System.Windows.Forms.SendKeys]::SendWait("adadan yazi "); Start-Sleep 2
Shot "13c-ada-yazi"
Check "ada içinde yazılabiliyor" ((Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json")) -match "adadan yazi")
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Away
Check "Esc adayı kapatıyor" ((PillWidth) -lt 230)
# Ada kapalıyken paletten eklenen not, adadaki eski metnin altında kaybolmamalı.
Key 0x11, 0x12, 0x20; Start-Sleep 2
[System.Windows.Forms.SendKeys]::SendWait("not: sonradan gelen{ENTER}"); Start-Sleep 2
[Smoke.Win]::SetCursorPos($mid, 20) | Out-Null; Start-Sleep 1
Tab 5; Start-Sleep 1; Click ($mid + 80) 150
[System.Windows.Forms.SendKeys]::SendWait("ek "); Start-Sleep 2
Shot "13c2-ada-palet-notu"
$notes = Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json")
Check "paletten gelen not adada yazınca kaybolmuyor" ($notes -match "sonradan gelen" -and $notes -match "ek ")
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Away
[Smoke.Win]::SetCursorPos($mid, 20) | Out-Null; Start-Sleep 1
Tab 5
Drag ($mid - 150) 173 300 560
Shot "13d-disari"
Drop
$o = Own "Notes"; Write-Host "çıkan widget: $($o.X), $($o.Y)"
Check "dışarı sürüklenen widget masaüstünde" ((Widgets) -eq 5 -and $o.Visible)
Check "bırakılan yerde duruyor" ([Math]::Abs($o.X - 240) -lt 60 -and $o.Y -gt 380)

# Adayı taşı: ortadan sola, sonra alt kenara (yukarı doğru açılmalı), sonra üst ortaya (oturmalı).
function Place { (Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json).Island }
function IsBlack($x, $y) { $bmp = New-Object System.Drawing.Bitmap 1, 1; $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size); $c = $bmp.GetPixel(0, 0); $g.Dispose(); $bmp.Dispose(); $c.R + $c.G + $c.B -eq 0 }
Away
Drag $mid 20 180 300; Drop; Away
Shot "14a-solda"
$i1 = Place; Write-Host "ada: $($i1.X), $($i1.Y)"
Check "ada bırakılan yere taşınıyor" ([Math]::Abs($i1.X - 180 / $screen.Width) -lt 0.01 -and (IsBlack 180 292) -and -not (IsBlack $mid 13))
[Smoke.Win]::SetCursorPos(180, 300) | Out-Null; Start-Sleep 1
Shot "14b-solda-acik"
Check "kenarda ekran içinde açılıyor" ((IsBlack 10 340) -and (IsBlack 420 340))
Drag 180 300 600 700; Drop; Away
[Smoke.Win]::SetCursorPos(600, 700) | Out-Null; Start-Sleep 1
Shot "14c-altta-acik"
Check "altta yukarı doğru açılıyor" ((IsBlack 600 640) -and (Texts) -match "Müzik")
[Smoke.Win]::SetCursorPos(200, 400) | Out-Null; Start-Sleep 1
Drag 600 700 ($mid + 12) 24; Drop; Away
$i2 = Place; Write-Host "ada: $($i2.X), $($i2.Y)"
Check "ada üst ortaya oturuyor" ($i2.X -eq 0.5 -and $i2.Y -eq 0 -and (PillWidth) -gt 30)

# İzin kapalıyken Outlook bağlı olsa da diğer programlar için izin istenmeli; verilince haber vermeli.
Stop-Process -Id $p.Id; Start-Sleep 1
Set-ItemProperty $consent Value Deny; Set-ItemProperty "$consent\NonPackaged" Value Deny
$fake = Start-Process powershell -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile", "-MTA", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "fake-outlook.ps1"), "-Dir", $dir
Start-Sleep 5
$script:p = Start-Process $Exe -PassThru; Start-Sleep 24
Shot "15a-izin"
Check "Outlook bağlıyken de izin isteniyor" ((PillWidth) -gt 270 -and (Texts) -match "Chrome ve diğer bildirimler")
Click $mid 26; Start-Sleep 3
Check "tıklayınca izin sayfası açılıyor" ([bool](Get-Process SystemSettings -ErrorAction SilentlyContinue))
Shot "15b-izin-sayfasi"
Set-ItemProperty $consent Value Allow; Set-ItemProperty "$consent\NonPackaged" Value Allow
Away; $seen = ""; foreach ($i in 1..30) { Start-Sleep -Milliseconds 400; if ((PillWidth) -gt 270) { Start-Sleep -Milliseconds 400; $seen = Texts; break } }
Check "izin verilince haber veriyor" ($seen -match "Bildirimler açık")
Stop-Process -Id $fake.Id
}
elseif ($Part -eq 4) {
function Saved { Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json }
# Yazı kutusunun içeriği (ekran okuyucuların okuduğu değer).
function Value($name) {
  $c = New-Object System.Windows.Automation.AndCondition (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id), (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $name)
  $e = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst("Descendants", $c)
  if (-not $e) { return "" }
  $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
}
function Ask($text) { PressButton "Sorgulanacak adres"; [System.Windows.Forms.SendKeys]::SendWait("^a$text"); Start-Sleep -Milliseconds 500 }
# Mesaj gelene kadar bekler ve o andaki yazıları döndürür.
function WaitMessage($seconds) { foreach ($i in 1..($seconds * 4)) { Start-Sleep -Milliseconds 250; if ((PillWidth) -gt 270) { Start-Sleep -Milliseconds 300; return Texts } }; "" }
function Palette { Key 0x11, 0x12, 0x20; Start-Sleep 2 }
function PaletteOpen { @([Smoke.Win]::Titles($p.Id)) -contains "Yüzer Ada Komut Paleti" }

# Sunucu izleme: üçü de erişilebilir görünmeli.
Start-Sleep 6; Hover; Tab 6; Start-Sleep 1; $t = Texts; Shot "16a-sunucular"
Check "Araçlar sekmesi açılıyor" ($t -match "Sunucular" -and $t -match "Komutlar")
Check "izlenen sunucular erişilebilir" ($t -match "3 adres · hepsi erişilebilir" -and $t -match "Erişilebilir")
Away
Check "sorun yokken adada uyarı yok" ((PillWidth) -lt 230 -and (Texts) -notmatch "Yanıt vermeyen sunucu")

# Sunucu kapanınca ada haber vermeli, dar adada uyarı kalmalı; açılınca yine haber vermeli.
Stop-Process -Id $web.Id
$seen = WaitMessage 40; Shot "16b-dustu"
Check "sunucu düşünce ada haber veriyor" ($seen -match "yanıt vermiyor")
Start-Sleep 14; $t = Texts; Shot "16c-uyari"
Check "düşen sunucu sayısı adada duruyor" ((PillWidth) -lt 230 -and $t -match "Yanıt vermeyen sunucu: 2")
Hover; Tab 6; Start-Sleep 1; $t = Texts; Shot "16d-dusen-liste"
Check "listede düşenler görünüyor" ($t -match "3 adresten 2 tanesi yanıt vermiyor" -and $t -match "Yanıt vermiyor")
Away
$web = StartSite
$seen = WaitMessage 40
Check "sunucu dönünce ada haber veriyor" ($seen -match "yeniden erişilebilir")
Start-Sleep 12

# Satıra tıklayınca web arayüzü tarayıcıda açılmalı. Tarayıcı, yoklamadan farklı olarak
# sayfanın simgesini de ister; istek günlüğünde ona bakılır.
function ClickServer($name) {
  $c = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), "Kaldır: $name"
  $q = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst("Descendants", $c).Current.BoundingRectangle
  Click ([int]($q.X - 260)) ([int]($q.Y + $q.Height / 2))
}
function IconRequests { @(Get-ChildItem $site -Filter "istek-*.txt" | ForEach-Object { Select-String -Path $_.FullName -Pattern "favicon" }).Count }
function CloseBrowsers { Get-Process msedge, chrome, firefox, iexplore -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2 }
Hover; Tab 6; ClickServer "Kapi"; Write-Host "özet: $(Texts)"
foreach ($i in 1..45) { if ((IconRequests) -gt 0) { break }; Start-Sleep 1 }; Start-Sleep 2; Shot "16f-web-arayuzu" # Tarayıcının ilk açılışı uzun sürebilir.
Check "sunucuya tıklayınca web arayüzü tarayıcıda açılıyor" ((IconRequests) -gt 0)
CloseBrowsers; Away

# Listeye adres ekle, kaldır.
Hover; Tab 6
PressButton "İzlenecek adres"; [System.Windows.Forms.SendKeys]::SendWait("Yazici = 127.0.0.1:9{ENTER}"); Start-Sleep 2
Shot "16e-eklendi"
$m = @((Saved).Tools.Monitors); Write-Host "izlenen: $($m.Name -join ', ')"
Check "adres adıyla ekleniyor" ($m.Count -eq 4 -and $m[3].Name -eq "Yazici" -and $m[3].Address -eq "127.0.0.1:9")
PressButton "İzlenecek adres"; [System.Windows.Forms.SendKeys]::SendWait("ftp://olmaz{ENTER}"); Start-Sleep 1
Check "bozuk adres eklenmiyor" ((Texts) -match "Adres anlaşılamadı" -and @((Saved).Tools.Monitors).Count -eq 4)
PressButton "Kaldır: Yazici"; Start-Sleep 1
Check "adres kaldırılıyor" (@((Saved).Tools.Monitors).Count -eq 3)

# Ağ araçları.
PressButton "Ağ araçları"; Start-Sleep 1
Ask "127.0.0.1{ENTER}"; Start-Sleep 5; $v = Value "Sonuç"; Shot "17a-ping"; Write-Host "ping: $($v -replace "`r?`n", ' / ')"
Check "ping sonucu yazıyor" ($v -match "4 gönderildi, 4 alındı, %0 kayıp")
Ask "127.0.0.1:8765,59999"; PressButton "Port"; Start-Sleep 5; $v = Value "Sonuç"; Shot "17b-port"; Write-Host "port: $($v -replace "`r?`n", ' / ')"
Check "açık ve kapalı kapı ayırt ediliyor" ($v -match "8765: açık" -and $v -match "59999: kapalı")
Ask "localhost"; PressButton "DNS"; Start-Sleep 4; $v = Value "Sonuç"; Write-Host "dns: $($v -replace "`r?`n", ' / ')"
Check "DNS sorgusu adres veriyor" ($v -match "^localhost" -and $v -match "127\.0\.0\.1|::1")
Ask "127.0.0.1"; PressButton "Yol"; Start-Sleep 5; $v = Value "Sonuç"; Shot "17c-yol"; Write-Host "yol: $($v -replace "`r?`n", ' / ')"
Check "yol izleme hedefe varıyor" ($v -match " 1  127\.0\.0\.1")
PressButton "IP bilgim"; Start-Sleep 2; $v = Value "Sonuç"; Shot "17d-ip"
Check "IP bilgisi bilgisayar adını gösteriyor" ($v -match "Bilgisayar: $env:COMPUTERNAME")
Ask "bu adres olmaz"; PressButton "Ping"; Start-Sleep 1
Check "bozuk adres uyarı veriyor" ((Value "Sonuç") -match "Adres anlaşılamadı")

# Hızlı komutlar.
PressButton "Komutlar"; Start-Sleep 1; $t = Texts; Shot "18a-komutlar"
Check "hazır ve eklenen komutlar listeleniyor" ($t -match "Hizmetler" -and $t -match "Olay Görüntüleyicisi" -and $t -match "Deneme Defteri")
PressButton "Deneme Defteri"; Start-Sleep 4
Check "hızlı komut programı açıyor" ([bool](Get-Process notepad -ErrorAction SilentlyContinue))
Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process; Start-Sleep 1
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Away; Start-Sleep 2

# Komut paleti: Ctrl+Alt+Boşluk ile açılır, yazılır, Enter çalıştırır.
Palette; Shot "19a-palet"
Check "kısayol komut paletini açıyor" (PaletteOpen)
[System.Windows.Forms.SendKeys]::SendWait("deneme def"); Start-Sleep 1; $t = Texts; Shot "19b-palet-arama"
Check "palet yazılanı buluyor" ($t -match "Deneme Defteri")
[System.Windows.Forms.SendKeys]::SendWait("{ENTER}"); Start-Sleep 4
Check "palet komutu çalıştırıp kapanıyor" ([bool](Get-Process notepad -ErrorAction SilentlyContinue) -and -not (PaletteOpen))
Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process; Start-Sleep 1
Palette; Palette
Check "kısayola ikinci basış paleti kapatıyor" (-not (PaletteOpen))
Palette; [System.Windows.Forms.SendKeys]::SendWait("gor yon"); Start-Sleep 1; $t = Texts; Shot "19c-palet-turkce"
Check "palet Türkçe harfsiz yazılanı buluyor" ($t -match "Görev Yöneticisi")
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Start-Sleep 1
Check "Esc paleti kapatıyor" (-not (PaletteOpen))
Palette; [System.Windows.Forms.SendKeys]::SendWait("not: paletten gelen not{ENTER}"); Start-Sleep 2
Check "paletten not ekleniyor" ((Saved).Notes -match "paletten gelen not" -and (Saved).Notes -match "unutma")
Palette; [System.Windows.Forms.SendKeys]::SendWait("2 dk"); Start-Sleep 1; $t = Texts; Shot "19d-palet-sure"
Check "palet süreyi tanıyor" ($t -match "Geri sayım başlat: 2 dk")
[System.Windows.Forms.SendKeys]::SendWait("{ENTER}"); Start-Sleep 2; $t = Texts; Shot "19e-sayac"
$a = [regex]::Match($t, '01:5\d').Value; Start-Sleep 2; $b = [regex]::Match((Texts), '01:5\d').Value
Check "paletten geri sayım başlıyor" ($a -and $b -and $a -ne $b)
Palette; [System.Windows.Forms.SendKeys]::SendWait("ping 127.0.0.1{ENTER}"); Start-Sleep 4; $v = Value "Sonuç"; Shot "19f-palet-ping"
Check "paletten ping Araçlar sekmesinde çalışıyor" ($v -match "4 gönderildi, 4 alındı")
Away; Start-Sleep 8
# Uzun süren aracın sonucu, fare adada olmasa da okunacak kadar durmalı (192.0.2.1 belgelere ayrılmıştır, yanıt vermez).
Palette; [System.Windows.Forms.SendKeys]::SendWait("ping 192.0.2.1{ENTER}"); Start-Sleep 12; $v = Value "Sonuç"; Shot "19g-palet-uzun-ping"; Write-Host "ping: $($v -replace "`r?`n", ' / ')"
Check "uzun ping'in sonucu okunabiliyor" ((PillWidth) -gt 270 -and $v -match "gönderildi, 0 alındı")
Palette; [System.Windows.Forms.SendKeys]::SendWait("dns onb"); Start-Sleep 1; $t = Texts; Shot "19h-palet-dns"
Check "adı yazılan komut sorgunun önünde" ($t -match "DNS önbelleğini temizle.*DNS sorgusu: onb")
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Start-Sleep 1
Away; Start-Sleep 8

# Kısayol tuşları: kayıtlı kısayol sekmeyi açar; yenisi pencereden atanır ve hemen çalışır.
Key 0x11, 0x12, 0x54; Start-Sleep 2; $t = Texts; Shot "20a-kisayol-sekme"
Check "kayıtlı kısayol Araçlar sekmesini açıyor" ((PillWidth) -gt 270 -and $t -match "Sunucular")
Start-Sleep 8
Palette; [System.Windows.Forms.SendKeys]::SendWait("kisayol tus{ENTER}"); Start-Sleep 3; Shot "20b-kisayol-penceresi"
Check "kısayol penceresi açılıyor" (@([Smoke.Win]::Titles($p.Id)) -contains "Kısayol tuşları")
PressButton "Pomodoro'yu başlat / durdur kısayolu"; Start-Sleep 1; Shot "20c-kayit"
Key 0x11, 0x12, 0x50; Start-Sleep 2; Shot "20d-atandi"
Write-Host "kayıt: $((Saved).Tools.Hotkeys | ConvertTo-Json -Compress)"
Check "basılan tuşlar kısayol olarak kaydediliyor" ((Saved).Tools.Hotkeys.pomodoro -eq "Ctrl+Alt+P")
PressButton "Kapat"; Start-Sleep 2
Key 0x11, 0x12, 0x50; Start-Sleep 2; Hover; Tab 0; $t = Texts; Shot "20e-pomodoro"
Check "yeni kısayol Pomodoro'yu başlatıyor" ($t -match "1\. tur")
Away
Stop-Process -Id $web.Id
}
elseif ($Part -eq 5) {
function Saved { Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json }
function WaitMessage($seconds, $pattern) { foreach ($i in 1..($seconds * 3)) { Start-Sleep -Milliseconds 330; if ((PillWidth) -gt 270) { $t = Texts; if ($t -match $pattern) { return $t } } }; "" }
function WaitText($seconds, $pattern) { foreach ($i in 1..$seconds) { $t = Texts; if ($t -match $pattern) { return $t }; Start-Sleep 1 }; $t }

# Takvim: biri birazdan başlayan yinelenen bir randevu, biri iptal edilmiş, biri yarın.
$dir = Join-Path $env:TEMP "outlook"; New-Item -ItemType Directory -Force $dir | Out-Null
$key = "HKCU:\Software\Classes\Outlook.Application\CLSID"
New-Item $key -Force | Out-Null; Set-Item $key "{0006F03A-0000-0000-C000-000000000046}"
"10|Eski Gönderen|Eski konu" | Set-Content -Encoding utf8 "$dir\mails.txt"
$soon = (Get-Date).AddMinutes(9); $inv = [cultureinfo]::InvariantCulture
@("m1|Bütçe toplantısı|$($soon.ToString('yyyy-MM-dd HH:mm', $inv))|45|Toplantı Odası 2|1|0"
  "m2|İptal edilen görüşme|$($soon.ToString('yyyy-MM-dd HH:mm', $inv))|30||0|5"
  "m3|Yedekleme denetimi|$((Get-Date).Date.AddDays(1).AddHours(9).ToString('yyyy-MM-dd HH:mm', $inv))|30|Teams|0|0") | Set-Content -Encoding utf8 "$dir\meetings.txt"
$fake = Start-Process powershell -PassThru -WindowStyle Hidden -RedirectStandardOutput "$dir\out.txt" -RedirectStandardError "$dir\err.txt" -ArgumentList "-NoProfile", "-MTA", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "fake-outlook.ps1"), "-Dir", $dir
$seen = WaitMessage 40 "Bütçe toplantısı"; Shot "21a-randevu-uyari"
Get-Content "$dir\out.txt", "$dir\err.txt"; Write-Host "süzgeç: $(Get-Content "$dir\filter.txt" -ErrorAction SilentlyContinue)"
Check "yaklaşan randevu adada haber veriliyor" ($seen -match "dk sonra" -and $seen -match "Toplantı Odası 2")
Click $mid 26; Start-Sleep 3; Away
$opened = Get-Content "$dir\opened.txt" -ErrorAction SilentlyContinue; Write-Host "açılan: $opened"
Check "tıklayınca randevunun o günkü örneği açılıyor" ($opened -eq "m1@$($soon.ToString('HH:mm'))")
Start-Sleep 8; $t = Texts; Shot "21b-geri-sayim"
Check "randevuya kalan dakika adada duruyor" ($t -match "Randevuya kalan: \d+ dk")
Hover; Tab 0; Start-Sleep 1; $t = Texts; Shot "21c-ana"
Check "Ana sekmede sıradaki randevu yazıyor" ($t -match "Bütçe toplantısı" -and $t -match "dk sonra")
Tab 5; Start-Sleep 1; $t = Texts; Shot "21d-takvim"
Check "takvim widget'ı günleri gösteriyor" ($t -match "Bugün" -and $t -match "Yarın" -and $t -match "Yedekleme denetimi")
Check "iptal edilen randevu görünmüyor" ($t -notmatch "İptal edilen")

# Süreler: gerçek internet; .com RDAP'tan, .tr WHOIS'ten okunur.
Tab 6; PressButton "Süreler"; $t = WaitText 60 "SSL \d+ gün · Alan adı \d+ gün.*SSL \d+ gün · Alan adı \d+ gün"; Shot "22a-sureler"
Write-Host "süre: $([regex]::Matches($t, 'SSL[^|]+').Value -join ' / ')"
Check "sertifika ve alan adı süreleri okunuyor" ($t -match "SSL \d+ gün · Alan adı \d+ gün.*SSL \d+ gün · Alan adı \d+ gün")
$tls = Start-Process powershell -PassThru -WindowStyle Hidden -RedirectStandardOutput "$dir\tls.txt" -ArgumentList "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "expired-tls.ps1"), "-Port", "8443"
foreach ($i in 1..30) { if (Get-Content "$dir\tls.txt" -ErrorAction SilentlyContinue) { break }; Start-Sleep 1 }
PressButton "Süresi izlenecek adres"; [System.Windows.Forms.SendKeys]::SendWait("localhost:8443{ENTER}")
$t = WaitText 40 "SSL \d+ gün önce bitti"; Shot "22b-suresi-dolan"
Check "süresi dolmuş sertifika görülüyor" ($t -match "SSL \d+ gün önce bitti")
Check "görülmeyen bitiş haberi söylendi sayılmıyor" ([string](((Saved).Tools.ExpiryAlerts) | ConvertTo-Json) -notmatch "localhost:8443")
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Away; Start-Sleep 9
$seen = WaitMessage 10 "localhost:8443"; Shot "22c-sure-haberi"
Check "bitiş haberi tıklanana kadar adada kalıyor" ($seen -match "Süre takibi" -and $seen -match "localhost:8443")
Click $mid 26; Start-Sleep 2; $t = Texts; Shot "22d-haberden-sureler"
Check "habere tıklayınca süreler açılıyor" ($t -match "Süresi izlenecek adres" -or $t -match "SSL \d+ gün önce bitti")
Check "görülen bitiş haberi yinelenmesin diye kaydediliyor" ([string](((Saved).Tools.ExpiryAlerts) | ConvertTo-Json) -match "localhost:8443")
PressButton "Süreyi kaldır: localhost:8443"; Start-Sleep 1
Check "süre listeden kaldırılıyor" (@((Saved).Tools.Expiries).Count -eq 2)
Write-Host "tls: $(Get-Content "$dir\tls.txt")"; Stop-Process -Id $tls.Id -ErrorAction SilentlyContinue

# Windows hizmetleri.
PressButton "Windows hizmetleri"; $t = WaitText 20 "Çalışıyor"; Shot "23a-hizmetler"
Check "izlenen hizmet çalışıyor görünüyor" ($t -match "Print Spooler" -and $t -match "Çalışıyor")
PressButton "İzlenecek hizmet"; [System.Windows.Forms.SendKeys]::SendWait("windows time"); $t = WaitText 6 "Ekle"; Shot "23b-hizmet-arama"
Check "hizmet adıyla bulunuyor" ($t -match "Windows Time")
[System.Windows.Forms.SendKeys]::SendWait("{ENTER}"); Start-Sleep 3
Check "hizmet listeye ekleniyor" (@((Saved).Tools.Services) -contains "W32Time")
PressButton "Hizmeti kaldır: W32Time"; Start-Sleep 2
Check "hizmet listeden kaldırılıyor" (@((Saved).Tools.Services).Count -eq 1)
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Away; Start-Sleep 2
Stop-Service Spooler -Force
$seen = WaitMessage 40 "Print Spooler durdu"; Shot "23c-hizmet-durdu"
Check "hizmet durunca ada haber veriyor" ($seen -match "Print Spooler durdu")
Start-Sleep 8; $t = Texts
Check "duran hizmet adada sayılıyor" ($t -match "durmuş hizmet: 1")
Start-Service Spooler
Check "hizmet dönünce ada haber veriyor" ((WaitMessage 40 "yeniden çalışıyor") -match "Print Spooler yeniden çalışıyor")

# Olay günlüğü: gerçek kaynakla yazılmış bir disk hatası.
Start-Sleep 7
powershell -NoProfile -Command "Write-EventLog -LogName System -Source disk -EventId 7 -EntryType Error -Message 'Deneme kaydi'"
$seen = WaitMessage 40 "Diskte bozuk bölüm"; Shot "24a-olay"
Check "önemli olay adada haber veriliyor" ($seen -match "Diskte bozuk bölüm bulundu")
Start-Sleep 7; Hover; Tab 6; PressButton "Windows hizmetleri"; $t = WaitText 5 "Diskte bozuk"; Shot "24b-olay-liste"
Check "olay listede görünüyor" ($t -match "Olay günlüğündeki son sorunlar" -and $t -match "Diskte bozuk bölüm bulundu")
Away
Stop-Process -Id $fake.Id
}
elseif ($Part -eq 6) {
# Görünüm: renk, yazı tipi, boyut ve sekmeler ekrandaki pikselden ve ayar dosyasından denetlenir.
function Saved { Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json }
function El($name) {
  $c = New-Object System.Windows.Automation.AndCondition (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id), (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $name)
  $e = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst("Descendants", $c)
  if (-not $e) { Write-Host "öğe yok: $name" }; $e
}
function Do-Invoke($name) { $e = El $name; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }; Start-Sleep -Milliseconds 700 }
function Do-Toggle($name) { $e = El $name; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }; Start-Sleep -Milliseconds 700 }
function Do-Text($name, $text) { $e = El $name; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text) }; Start-Sleep -Milliseconds 700 }
function Do-Slide($name, $value) { $e = El $name; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).SetValue($value) }; Start-Sleep -Milliseconds 700 }
function Do-Select($name) { $e = El $name; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() }; Start-Sleep -Milliseconds 700 }
function LookOpen { @([Smoke.Win]::Titles($p.Id)) -contains "Görünüm" }

Key 0x11, 0x12, 0x20; Start-Sleep 2; [System.Windows.Forms.SendKeys]::SendWait("görünüm"); Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait("{ENTER}"); Start-Sleep 3
Shot "25a-gorunum"
Check "görünüm penceresi paletten açılıyor" (LookOpen)
Check "görünüm açılınca ada örnek olsun diye açılıyor" ((Pixel ($mid - 205) 60) -eq "#000000")
PressButton "Görünüm: Kâğıt"; Start-Sleep 2; $c = Pixel ($mid - 205) 60; Shot "25b-kagit"; Write-Host "ada rengi: $c"
Check "hazır görünüm adaya uygulanıyor" ($c -eq "#F6F3EC")
Check "görünüm kaydediliyor" ((Saved).Look.Colors.Island -eq "#F6F3EC" -and (Saved).Look.Colors.Widget -eq "#FBF9F4")
Do-Invoke "Görünüm: Lacivert"; Start-Sleep 1; Shot "25c-lacivert"
Do-Text "Ada zemini renk kodu" "#5A1030"; Start-Sleep 1; $c = Pixel ($mid - 205) 60; Write-Host "ada rengi: $c"
Check "renk kodu yazılınca ada değişiyor" ($c -eq "#5A1030")
Do-Text "Vurgu renk kodu" "#FF9E6D"
Do-Text "Yazı tipi araması" "georgia"; Do-Select "Georgia"; Start-Sleep 2; Shot "25d-georgia"
Check "yazı tipi seçiliyor" ((Saved).Look.Font -eq "Georgia")
Do-Slide "Ada: Boyut" 130; Start-Sleep 2; $c = Pixel ($mid - 268) 75; Shot "25e-buyuk"; Write-Host "büyük ada: $c"
Check "ada büyüyor" ($c -eq "#5A1030" -and (Saved).Look.IslandScale -eq 1.3)
Do-Toggle "Sekme: Raf"; Do-Invoke "Araçlar: öne al"; Start-Sleep 1; $t = Texts; Shot "25f-sekmeler"
Check "gizlenen sekme adadan kalkıyor" ($t -notmatch "Raf sekmesi" -and $t -match "Pano sekmesi")
Check "sekmenin yeri değişiyor" ($t.IndexOf("Araçlar sekmesi") -gt 0 -and $t.IndexOf("Araçlar sekmesi") -lt $t.IndexOf("Widget'lar sekmesi"))
Do-Toggle "Bildirim gelince gökkuşağı parlasın"; Start-Sleep 1; Check "gökkuşağı kapatılabiliyor" ((Saved).Look.Rainbow -eq $false)
Do-Text "Görünümün adı" "Ofis"; Do-Invoke "Kaydet"; Start-Sleep 1
Check "kendi görünümü adıyla saklanıyor" (@((Saved).Look.Saved)[0].Name -eq "Ofis" -and @((Saved).Look.Saved)[0].Colors.Island -eq "#5A1030")
(El "Görünümün adı").SetFocus(); [System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Start-Sleep 1
Check "Esc pencereyi kapatıyor" (-not (LookOpen))
Away; Start-Sleep 9; $c = Pixel $mid 13; Shot "25g-dar"; Write-Host "dar ada: $c"
Check "dar ada seçilen renkte" ($c -eq "#5A1030")

# Uygulama yeniden açılınca görünüm yerinde olmalı.
Stop-Process -Id $p.Id; Start-Sleep 2; $script:p = Start-Process $Exe -PassThru; Start-Sleep 12; Away; Start-Sleep 3
$c = Pixel $mid 13; Shot "25h-yeniden"; Write-Host "yeniden açılışta: $c"
Check "görünüm yeniden açılışta korunuyor" ($c -eq "#5A1030")

# Adanın üst şeridindeki sağ tık menüsü ve varsayılana dönüş.
Hover; Start-Sleep 1; [Smoke.Win]::SetCursorPos($mid + 60, 44) | Out-Null; Start-Sleep -Milliseconds 500
[Smoke.Win]::mouse_event(8, 0, 0, 0, [UIntPtr]::Zero); [Smoke.Win]::mouse_event(16, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep 1; Shot "25i-menu"
PressButton "Görünümü düzenle…"; Start-Sleep 2
Check "görünüm adanın sağ tık menüsünden açılıyor" (LookOpen)
Do-Invoke "Varsayılana dön"; Start-Sleep 2; $c = Pixel ($mid - 205) 60; $t = Texts; Shot "25j-varsayilan"
Check "varsayılana dönülüyor" ($c -eq "#000000" -and $t -match "Raf sekmesi" -and (Saved).Look.Font -eq "" -and (Saved).Look.IslandScale -eq 1 -and (Saved).Look.Rainbow)
Check "saklanan görünüm varsayılana dönünce kalıyor" ($t -match "Görünüm: Ofis")
}

elseif ($Part -eq 7) {
# Üçüncü paket: süreçler, hazır metinler, parola, alt ağ, uyandırma, dünya saatleri, kurlar, Pomodoro sayacı, dolu kısayol.
function Saved { Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json }
function WaitText($seconds, $pattern) { foreach ($i in 1..$seconds) { $t = Texts; if ($t -match $pattern) { return $t }; Start-Sleep 1 }; $t }
function Value($name) {
  $c = New-Object System.Windows.Automation.AndCondition (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id), (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $name)
  $e = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst("Descendants", $c)
  if ($e) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } }
function Send($keys) { [System.Windows.Forms.SendKeys]::SendWait($keys); Start-Sleep -Milliseconds 700 }

# Paletin tuşu açılıştan önce başka bir programa verilmişti.
Write-Host "palet tuşu: $((Saved).Tools.Hotkeys.palette)"
Check "dolu palet kısayolu yerine boş bir tuş saklanıyor" ((Saved).Tools.Hotkeys.palette -eq "Ctrl+Alt+Shift+Space")
Check "yeni palet kısayolu adada haber veriliyor" ($firstTexts -match "Ctrl\+Alt\+Shift\+Boşluk\|Komut paletinin yeni tuşu")
Check "habere tıklayınca kısayollar penceresi açılıyor" $hotkeysOpen
Key 0x11, 0x12, 0x10, 0x20; Start-Sleep 2
Check "palet yeni tuşla açılıyor" (@([Smoke.Win]::Titles($p.Id)) -contains "Yüzer Ada Komut Paleti")
Send "{ESC}"; Start-Sleep 1

# Süreçler: işlemciyi yoran bir program listede görünmeli ve iki adımda sonlanmalı.
$busy = Start-Process python -PassThru -WindowStyle Hidden -ArgumentList "-c", "`"while True: pass`""
Hover; Tab 6; PressButton "Süreçler"; Away; Hover; Tab 6; $t = WaitText 15 "python"; Start-Sleep 3; $t = Texts; Shot "30a-surecler"
Write-Host "süreç: $([regex]::Match($t, 'python[^|]*\|?[^|]*').Value)"
Check "işlemciyi yoran program listede" ($t -match "python")
Check "işlemci ve bellek yazıyor" ($t -match "%\d+,\d  ·  \d+(,\d)? [MG]B")
Check "Windows süreçlerinde sonlandırma düğmesi yok" ($t -notmatch "Sonlandır: (svchost|System|explorer|dwm|YuzerAda)")
PressButton "Sonlandır: python"; $t = Texts; Shot "30b-onay"
Check "sonlandırmadan önce soruluyor" ($t -match "Sonlandırılsın mı" -and -not $busy.HasExited)
PressButton "Sonlandırmayı onayla: python"; Start-Sleep 2; $t = Texts
Check "onaylanınca program sonlanıyor" ($busy.HasExited -and $t -match "python sonlandırıldı")
PressButton "Belleğe göre sırala"; Start-Sleep 1; Shot "30c-bellek"

# Hazır metinler.
PressButton "Metinler"; PressButton "Yeni metin"; Send "Kapanis"; Send "{TAB}"; Send "Saygilarimla {{}tarih{}}"; Shot "31a-metin"
Send "^{ENTER}"; Start-Sleep 1; $t = Texts; Shot "31b-metinler"
Check "hazır metin kaydediliyor" (@((Saved).Tools.Snippets)[0].Name -eq "Kapanis" -and $t -match "Kapanis")
Away; Start-Sleep 1; Check "metin kaydedilince ada klavyeyi bırakıp kapanıyor" ((PillWidth) -lt 230)
Key 0x11, 0x12, 0x10, 0x20; Start-Sleep 2; Send "kapanis"; Shot "31c-palet"; Send "{ENTER}"; Start-Sleep 1
$clip = Get-Clipboard -Raw; Write-Host "pano: $clip"
Check "metin paletten kopyalanıyor, tarih yazılıyor" ($clip -match "^Saygilarimla $((Get-Date).ToString('dd\.MM\.yyyy'))$")

# Parola: kopyalanır ama adanın pano listesine girmez.
Hover; Tab 6; PressButton "Parola"; Start-Sleep 1; Shot "32a-parola"
PressButton "Parolayı kopyala"; $clip = Get-Clipboard -Raw
Check "parola kopyalanıyor" ($clip.Length -eq 16)
Tab 3; Start-Sleep 1; $t = Texts; Shot "32b-pano"
Check "parola pano geçmişine girmiyor" (-not $t.Contains($clip) -and $t -match "Saygilarimla")
Set-Clipboard "bos"

# Alt ağ.
Tab 6; PressButton "Alt ağ"; Start-Sleep 1
PressButton "Hesaplanacak alt ağ"; Send "10.1.2.3 255.255.252.0"; $r = Value "Alt ağ sonucu"; Shot "33a-alt-ag"; Write-Host "$r"
Check "alt ağ hesaplanıyor" ($r -match "10\.1\.0\.0/22" -and $r -match "10\.1\.0\.1 – 10\.1\.3\.254" -and $r -match "1\.022")

# Wake-on-LAN: paket yerel ağa çıkmalı.
$udp = New-Object System.Net.Sockets.UdpClient 9; $udp.Client.ReceiveTimeout = 5000
PressButton "Uyandır"; PressButton "Uyandırılacak cihaz"; Send "NAS = 02-11-22-33-44-55{ENTER}"; Start-Sleep 1; Shot "34a-uyandir"
Check "uyandırılacak cihaz ekleniyor" (@((Saved).Tools.WakeDevices)[0].Mac -eq "02:11:22:33:44:55")
Send "{ESC}"; Away; Key 0x11, 0x12, 0x10, 0x20; Start-Sleep 2; Send "uyandir nas"; Send "{ENTER}"; Start-Sleep 1; $t = Texts
$from = New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Any), 0
try { $packet = $udp.Receive([ref]$from) } catch { $packet = @() }; $udp.Dispose(); Write-Host "sihirli paket: $($packet.Count) bayt"
Check "uyandırma isteği adada bildiriliyor" ($t -match "NAS: uyandırma isteği gönderildi")
Check "sihirli paket ağa çıkıyor" ($packet.Count -eq 102 -and $packet[5] -eq 255 -and $packet[6] -eq 2 -and $packet[101] -eq 0x55)

# Dünya saatleri ve kurlar (gerçek internet).
Hover; Tab 5; PressButton "Dünya saatleri"; Start-Sleep 1
$t = WaitText 5 "Tokyo"; Shot "35a-dunya"
Check "dünya saatleri görünüyor" ($t -match "Londra" -and $t -match "New York" -and $t -match "Tokyo" -and $t -match "[+−]\d+ sa|aynı saat")
PressButton "Şehirleri seç"; Start-Sleep 1; PressButton "Şehir ara"; Send "berlin{ENTER}"; Shot "35b-sehir"; PressButton "Şehirleri seç"; $t = Texts; Shot "35c-dunya"
Check "aranan şehir ekleniyor" (@((Saved).Cities) -contains "Berlin" -and $t -match "Berlin")
Send "{ESC}"; Away; Hover; Tab 5
PressButton "Döviz ve altın"; $t = WaitText 30 "TCMB \d"
if ($t -match "Kurlar alınamadı, yeniden denenecek") { Write-Host "kurlar ilk istekte gelmedi, adanın yeniden denemesi bekleniyor"; $t = WaitText 280 "TCMB \d" } # Ada üç dakika sonra yeniden sorar.
Start-Sleep 1; Shot "36a-kurlar"
Write-Host "kurlar: $([regex]::Match($t, 'USD.{0,120}').Value)"
Check "döviz kurları okunuyor" ($t -match "USD" -and $t -match "\d+,\d{4} ₺")
Check "gram altın hesaplanıyor" ($t -match "Gram altın" -and $t -match "\d+\.\d{3},\d{2} ₺")
Check "önceki güne göre değişim yazıyor" ($t -match "%\d+,\d{2}")

# Pomodoro sayacı: bir dakikalık tur sonuna kadar sürer.
Tab 0; PressButton "Pomodoro"; Start-Sleep 1; $t = Texts; Shot "37a-pomodoro"
Check "haftanın turları görünüyor" ($t -match "Bugün 2 tur · 50 dk" -and $t -match "Bu hafta \d+ tur")
PressButton "Başlat"; Away; Start-Sleep 64; Hover; Tab 0; Start-Sleep 1; $t = Texts; Shot "37b-tur"
Check "biten tur sayılıyor" ($t -match "Bugün 3 tur · 51 dk" -and (Saved).Focus.((Get-Date).ToString("yyyy-MM-dd")).Rounds -eq 3)
PressButton "Sıradaki"; PressButton "Sıradaki"; Start-Sleep 1
Check "atlanan tur sayılmıyor" ((Saved).Focus.((Get-Date).ToString("yyyy-MM-dd")).Rounds -eq 3)
PressButton "İptal"; Away
}

elseif ($Part -eq 8) {
# Dördüncü paket: ekran görüntüsü, sunucu geçmişi, uzak bağlantılar, sunucu sağlığı, ayar yedeği, güncelleme.
function Saved { Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json }
function WaitText($seconds, $pattern) { foreach ($i in 1..$seconds) { $t = Texts; if ($t -match $pattern) { return $t }; Start-Sleep 1 }; $t }
function Send($keys) { [System.Windows.Forms.SendKeys]::SendWait($keys); Start-Sleep -Milliseconds 700 }
function Titles { @([Smoke.Win]::Titles($p.Id)) }
function WaitTitle($seconds, $pattern) { foreach ($i in 1..$seconds) { if ((Titles) -match $pattern) { return $true }; Start-Sleep 1 }; $false }
function Drag($x1, $y1, $x2, $y2) {
  [Smoke.Win]::SetCursorPos($x1, $y1) | Out-Null; Start-Sleep -Milliseconds 300; [Smoke.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
  foreach ($i in 1..8) { [Smoke.Win]::SetCursorPos([int]($x1 + ($x2 - $x1) * $i / 8), [int]($y1 + ($y2 - $y1) * $i / 8)) | Out-Null; Start-Sleep -Milliseconds 40 }
  [Smoke.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 500 }
# PowerShell 7'de panodan resim okunamaz; Windows Forms kullanılır.
function ClipSize { $i = [System.Windows.Forms.Clipboard]::GetImage(); if ($i) { $r = "$($i.Width)x$($i.Height)"; $script:clipImage = $i; $r } }

Check "deney geçerli: PrintScreen başka programda" ($held -eq "True")
# PrintScreen dolu: bölge seçmeye boş bir tuş bulunmalı, ada tek satırla söylemeli.
$t = Texts; Shot "40-kisayol"; $keys = (Saved).Tools.Hotkeys; Write-Host "bölge tuşu: $($keys.'shot:region')"
# Bu Windows yalın PrintScreen'i birden çok programa verebiliyor; o zaman tuş bizde kalır.
if ($bare -like "dolu*") { Check "dolu PrintScreen yerine boş bir tuş saklanıyor" ($keys.'shot:region' -and $keys.'shot:region' -ne "PrintScreen") }
Check "başka programdaki Shift+PrintScreen tuşsuz bırakılıyor" ($keys.'shot:last' -eq "")
Check "boştaki ekran görüntüsü tuşlarına dokunulmuyor" ($null -eq $keys.'shot:screen')
Check "tuş değişikliği adada haber veriliyor" ($t -match "Ekran görüntüsü · bazı tuşlar başka programda")
Click $mid 26; Start-Sleep 2; Check "habere tıklayınca kısayollar açılıyor" ((Titles) -contains "Kısayol tuşları"); $t = Texts; Shot "40b-kisayollar"
Check "ekran görüntüsü kısayolları listede" ($t -match "Ekran görüntüsü")
Key 0x12, 0x73; Away; Start-Sleep 1

# Tam ekran: düzenleyici açılmalı; ok, gizleme ve yazı konur, kopyalanır.
Key 0x11, 0x2C; Check "tam ekran tuşu düzenleyiciyi açıyor" (WaitTitle 10 "^Ekran görüntüsü · $($screen.Width) × $($screen.Height)$"); Start-Sleep 1; Shot "41a-duzenleyici"
$cx = [int]($screen.Width / 2); $cy = [int]($screen.Height / 2)
Drag ($cx - 150) ($cy - 80) ($cx + 60) ($cy + 20)
PressButton "Gizle (karele)"; Drag ($cx + 80) ($cy - 90) ($cx + 220) ($cy - 20)
PressButton "Numara"; Click ($cx - 200) $cy; Click ($cx - 200) ($cy + 50)
PressButton "Yazı"; Click ($cx - 120) ($cy + 70); Send "Deneme yazisi{ENTER}"; Shot "41b-isaretler"
PressButton "Seç ve taşı"; Drag ($cx - 200) $cy ($cx - 240) ($cy - 40); Shot "41c-tasima"
[System.Windows.Forms.Clipboard]::Clear(); Send "^c"; $size = ClipSize; Write-Host "pano: $size"
if ($clipImage) { $clipImage.Save((Join-Path $Out "41d-panodaki.png")) }
Check "düzenlenen görüntü tam boyda kopyalanıyor" ($size -eq "$($screen.Width)x$($screen.Height)")
Send "^z"; PressButton "Kırp"; Drag ($cx - 100) ($cy - 100) ($cx + 100) ($cy + 100); Shot "41e-kirpma"
Check "kırpınca boyut küçülüyor" (-not ((Titles) -match "Ekran görüntüsü · $($screen.Width) × "))
Send "^s"; $folder = Join-Path ([Environment]::GetFolderPath("MyPictures")) "Ekran Görüntüleri"; Start-Sleep 1
Check "dosyaya kaydediliyor" (@(Get-ChildItem $folder -Filter *.png -ErrorAction SilentlyContinue).Count -eq 1)
Send "{ESC}"; Start-Sleep 1; if ((Titles) -match "Ekran görüntüsü") { Send "{ESC}"; Start-Sleep 1 }
Check "kaydedilince soru sormadan kapanıyor" (-not ((Titles) -match "Ekran görüntüsü"))

# Bölge seçme (yeni tuşla), sonra aynı bölge.
$vk = @{ Ctrl = 0x11; Alt = 0x12; Shift = 0x10; Win = 0x5B; PrintScreen = 0x2C }; $combo = [byte[]]@("$(if ($keys.'shot:region') { $keys.'shot:region' } else { 'PrintScreen' })" -split "\+" | ForEach-Object { if ($vk[$_]) { $vk[$_] } else { [byte][char]$_ } })
Hover; Key $combo; $open = WaitTitle 5 "bölge seç"; [Smoke.Win]::SetCursorPos(400, 300) | Out-Null; Start-Sleep 1; Shot "42a-bolge"
Check "bölge seçme ekranı açılıyor" $open
Send "{ESC}"; Start-Sleep 1; Check "Esc vazgeçiriyor" (-not ((Titles) -match "bölge seç|Ekran görüntüsü"))
Key $combo; WaitTitle 5 "bölge seç" | Out-Null; Drag 300 250 599 449
Check "sürüklenen bölge piksel piksel alınıyor" (WaitTitle 5 "^Ekran görüntüsü · 300 × 200$"); Shot "42b-bolge-duzenleyici"
Send "{ESC}"; Start-Sleep 1; Key 0x11, 0x12, 0x20; Start-Sleep 2; Send "son bölge"; Send "{ENTER}"
Check "son bölge yeniden alınıyor" (WaitTitle 5 "^Ekran görüntüsü · 300 × 200$"); Send "{ESC}"; Start-Sleep 1

# Pencere tıklayarak ve etkin pencere tuşuyla; ayar "Kopyala".
Away; Hover; Tab 6; PressButton "Ekran görüntüsü"; Start-Sleep 1; $t = Texts; Shot "43a-ekran"
Check "ekran bölümünde tuşlar yazıyor" ($t -match "Tam ekran" -and $t -match "Ctrl\+PrintScreen|Ctrl\+Print")
PressButton "Kopyala"; Start-Sleep 1; Check "çekimden sonra ne olacağı saklanıyor" ((Saved).Shots.Target -eq "Clipboard"); Away
$note = Start-Process notepad -PassThru; Start-Sleep 4; [System.Windows.Forms.Clipboard]::Clear(); Key 0x12, 0x2C; Start-Sleep 3; $size = ClipSize; Shot "43b-pencere"; Write-Host "etkin pencere: $size"
if ($clipImage) { $clipImage.Save((Join-Path $Out "43c-pencere-pano.png")) }
Check "etkin pencere kopyalanıyor" ($size -and $size -ne "$($screen.Width)x$($screen.Height)")
Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process
Away; Start-Sleep 8 # "Kopyalandı" iletisi kapansın.

# Sunucu sağlığı.
Hover; Tab 6; PressButton "Sunucu sağlığı"; $t = WaitText 60 "$env:COMPUTERNAME\|[^|]*(%\d+|dolu)"; Start-Sleep 1; $t = Texts; Shot "44a-saglik"; Write-Host "sağlık: $([regex]::Match($t, 'Bu bilgisayar.{0,300}').Value)"
Check "bu bilgisayarın diski okunuyor" ($t -match "C: %\d+ · Bellek %\d+( · \d+ duran)?\|Bu bilgisayar")
Check "sunucu WinRM ile okunuyor" ($t -match "C: %\d+ · Bellek %\d+( · \d+ duran)?\|$env:COMPUTERNAME")
Check "ulaşılamayan sunucu söyleniyor" ($t -match "yok-boyle-sunucu\|[^|%]+")
PressButton "Bu bilgisayar"; $t = Texts; Shot "44b-ayrinti"; Check "tıklayınca diskler görünüyor" ($t -match "C:" -and $t -match "boş" -and $t -match "Bellek")

# Uzak bağlantılar: SSH bir komut penceresinde açılmalı.
PressButton "Uzak bağlantılar"; PressButton "Eklenecek bağlantı"; Send "Muhasebe = 10.0.0.5{ENTER}"
PressButton "Eklenecek tür: SSH"; PressButton "Eklenecek bağlantı"; Send "Web = deneme@127.0.0.1{ENTER}"; $t = Texts; Shot "45a-baglan"
Check "RDP ve SSH bağlantıları ekleniyor" (@((Saved).Tools.Remotes).Count -eq 2 -and $t -match "Muhasebe" -and $t -match "deneme@127.0.0.1")
PressButton "Web  deneme@127.0.0.1"; Start-Sleep 2; $ssh = @(Get-CimInstance Win32_Process -Filter "Name='ssh.exe' or Name='cmd.exe'" | Where-Object CommandLine -match "deneme@127.0.0.1"); Shot "45b-ssh"
Check "SSH komut penceresinde açılıyor" ($ssh.Count -ge 1); $ssh | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Key 0x11, 0x12, 0x20; Start-Sleep 2; Send "muhasebe"; $t = Texts; Shot "45c-palet"; Check "bağlantı palette bulunuyor" ($t -match "Muhasebe"); Send "{ESC}"; Start-Sleep 1

# Sunucu geçmişi.
Away; Hover; Tab 6; PressButton "Sunucular"; Start-Sleep 1; Shot "46a-sunucular"; PressButton "Geçmiş: Kapali"; Start-Sleep 1; $t = Texts; Shot "46b-gecmis"
Check "kapalı sunucunun geçmişi ve kesintisi görünüyor" ($t -match "%0" -and $t -match "Kesintiler \(1\)")
PressButton "Sunuculara dön"; PressButton "Geçmiş: Yerel"; Start-Sleep 1; $t = Texts; Shot "46c-gecmis"
Check "açık sunucu %100" ($t -match "%100" -and $t -match "Kayıtlı kesinti yok"); PressButton "Sunuculara dön"; Away

# Ayar yedeği: yedek alınır, ayar değişir, geri yüklenir; uygulama kendini yeniden açar.
$backup = "C:\ada-yedek.json" # TEMP yolundaki ~ SendKeys için Enter demektir.
Remove-Item $backup -ErrorAction SilentlyContinue
Key 0x11, 0x12, 0x20; Start-Sleep 2; Send "ayarları yedekle"; Send "{ENTER}"; Check "yedek penceresi açılıyor" (WaitTitle 20 "^Ayarları yedekle$"); Start-Sleep 2; Send $backup; Shot "47a-yedek"; Send "{ENTER}"; foreach ($i in 1..10) { Start-Sleep 1; if (Test-Path $backup) { break } }; Start-Sleep 1
Check "ayarlar dosyaya yedekleniyor" ((Test-Path $backup) -and (Get-Content -Raw $backup) -match "Muhasebe")
Hover; Tab 6; PressButton "Uzak bağlantılar"; PressButton "Bağlantıyı kaldır: Muhasebe"; Away
Check "deney geçerli: bağlantı silindi" (@((Saved).Tools.Remotes).Count -eq 1)
Key 0x11, 0x12, 0x20; Start-Sleep 2; Send "yedekten"; Send "{ENTER}"; Check "yedek seçme penceresi açılıyor" (WaitTitle 20 "^Ayar yedeğini seç$"); Start-Sleep 2; Send $backup; Send "{ENTER}"; Start-Sleep 2; Shot "47b-geri"; Send "{LEFT}{ENTER}"; Start-Sleep 12
$again = @(Get-Process YuzerAda -ErrorAction SilentlyContinue); Write-Host "süreç: $($again.Id)"
Check "geri yükleyince uygulama yeniden açılıyor" ($again.Count -eq 1 -and $again[0].Id -ne $p.Id)
if ($again.Count) { $script:p = $again[0] }
Check "yedekteki ayarlar geri geliyor" (@((Saved).Tools.Remotes).Count -eq 2 -and (Test-Path (Join-Path $data "settings.onceki.json")))
Write-Host "geçmiş: $((Get-Content -Raw (Join-Path $data "gecmis.json")).Substring(0, 120))"
Check "geçmiş yeniden açılışta korunuyor" ((Get-Content -Raw (Join-Path $data "gecmis.json")) -match "127\.0\.0\.1\|9")

# Güncelleme: indir, denetle, yerine geç, yeniden aç.
Key 0x11, 0x12, 0x20; Start-Sleep 2; Send "güncelle"; Shot "48a-palet"; Send "{ENTER}"; Start-Sleep 4; Shot "48b-soru"
Check "yeni sürüm soruluyor" ((Titles) -contains "Yüzer Ada güncellemesi"); Send "{ENTER}"
foreach ($i in 1..40) { Start-Sleep 1; $again = @(Get-Process YuzerAda -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$home8\YuzerAda.exe" -and $_.Id -ne $p.Id }); if ($again.Count) { break } }
if ($again.Count) { $script:p = $again[0] }; Start-Sleep 12; Shot "48c-guncellendi"
Check "indirilen sürüm yerine geçiyor" ((Get-FileHash "$home8\YuzerAda.exe").Hash.ToLower() -eq $newHash)
Check "güncellemeden sonra ada yeniden açılıyor" ($again.Count -eq 1 -and -not $p.HasExited -and (Island))
Start-Sleep 5; Check "kurulum artıkları siliniyor" (-not (Test-Path "$home8\YuzerAda.exe.eski") -and -not (Test-Path (Join-Path $data "guncelleme")))
Check "güncellemede ayarlar korunuyor" (@((Saved).Tools.Remotes).Count -eq 2)
}

elseif ($Part -in 9, 10) {
# Beşinci paket: canlı etkinlikler, denetim merkezi, Active Directory, ekrandan metin.
function Saved { Get-Content -Raw -Encoding utf8 (Join-Path $data "settings.json") | ConvertFrom-Json }
function WaitText($seconds, $pattern) { foreach ($i in 1..$seconds) { $t = Texts; if ($t -match $pattern) { return $t }; Start-Sleep 1 }; $t }
function Send($keys) { [System.Windows.Forms.SendKeys]::SendWait($keys); Start-Sleep -Milliseconds 700 }
function Titles { @([Smoke.Win]::Titles($p.Id)) }
function WaitTitle($seconds, $pattern) { foreach ($i in 1..$seconds) { if ((Titles) -match $pattern) { return $true }; Start-Sleep 1 }; $false }
function Palette($text) { Key 0x11, 0x12, 0x20; Start-Sleep 2; Send $text; Send "{ENTER}" }

if ($Part -eq 9) {
# Mikrofonu kullanan bir program varmış gibi Windows'un kaydı yazılır.
Away; $before = PillWidth
$mic = "HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged\C:#deneme#zoom.exe"
New-Item $mic -Force | Out-Null; Set-ItemProperty $mic LastUsedTimeStop 0 -Type QWord; Set-ItemProperty $mic LastUsedTimeStart ([DateTime]::UtcNow.ToFileTimeUtc()) -Type QWord
Start-Sleep 3; $with = PillWidth; Shot "50a-mikrofon-noktasi"; Write-Host "ada: $before, mikrofon kullanılırken $with"; Check "mikrofon kullanılırken adada nokta yanıyor" ($with -gt $before)
Hover; Tab 7; Start-Sleep 2; $t = Texts; Shot "50b-denetim"
Check "denetim merkezi açılıyor" ($t -match "Mikrofon" -and $t -match "Ses" -and $t -match "arlaklı")
Check "mikrofonu kullanan yazıyor" ($t -match "Mikrofon: Zoom")
Set-ItemProperty $mic LastUsedTimeStop ([DateTime]::UtcNow.ToFileTimeUtc()) -Type QWord; Start-Sleep 2
Check "kullanım bitince yazı değişiyor" ((Texts) -match "kullanılmıyor"); Away; Start-Sleep 1
Key 0x11, 0x12, 0x78; Start-Sleep -Milliseconds 700; $t = Texts; Shot "50c-mikrofon-tusu"; Check "mikrofon tuşu yanıt veriyor" ($t -match "Mikrofon (yok|kapalı|açık)"); Start-Sleep 3

# Canlı etkinlikler: gerçek bir medya oturumu ve geri sayım.
$player = Join-Path $env:TEMP "calar.ps1"
@'
[void][Windows.Media.Playback.MediaPlayer, Windows.Media, ContentType = WindowsRuntime]
$m = New-Object Windows.Media.Playback.MediaPlayer; $m.CommandManager.IsEnabled = $false; $c = $m.SystemMediaTransportControls; $c.IsEnabled = $true; $c.IsPlayEnabled = $true; $c.IsPauseEnabled = $true
$c.DisplayUpdater.Type = "Music"; $c.DisplayUpdater.MusicProperties.Title = "Deneme Şarkısı"; $c.DisplayUpdater.MusicProperties.Artist = "Sanatçı"; $c.DisplayUpdater.Update(); $c.PlaybackStatus = "Playing"; Start-Sleep 90
'@ | Set-Content -Encoding utf8BOM $player
$playing = Start-Process powershell -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $player
$t = WaitText 20 "Deneme Şarkısı"; Shot "51a-sarki"; Check "deney geçerli: şarkı adada" ($t -match "Deneme Şarkısı")
Palette "Geri sayım: 5 dk"; Start-Sleep 2; Away; $t = Texts; Shot "51b-iki-etkinlik"
Check "geri sayım ve şarkı yan yana duruyor" ($t -match "\|0?[45]:\d\d" -and $t -notmatch "\|Deneme Şarkısı")
$b = 0; foreach ($i in 0..200) { if ((Pixel ($mid + $i) 20) -eq "#000000") { $b = $i } }; Write-Host "kabarcığın sağ kenarı: $b"; Click ($mid + $b - 12) 20; Away; $t = Texts; Shot "51c-yer-degisti"
Check "kabarcığa tıklayınca yer değiştiriyorlar" ($t -match "\|Deneme Şarkısı" -and $t -match "\|[45](\||$)")
Stop-Process -Id $playing.Id; Start-Sleep 3; $t = Texts; Shot "51d-sarki-bitti"; Check "şarkı bitince geri sayım adaya dönüyor" ($t -match "\|0?[45]:\d\d"); Palette "geri sayımı iptal"; Away

# Active Directory.
Hover; Tab 6; PressButton "Active Directory"; PressButton "Kilitli hesapları göster"; $t = WaitText 20 "Kilitli\||yok\.|Yapılamadı"; Start-Sleep 1; $t = Texts; Shot "52a-kilitliler"
Check "kilitli hesap listeleniyor" ($t -match "Ayşe Yılmaz" -and $t -match "\|Kilitli\|" -and $t -notmatch "Mehmet Demir")
Check "tek sonucun ayrıntısı açılıyor" ($t -match "Muhasebe")
PressButton "Kilidi aç…"; $t = Texts; Shot "52b-onay"; Check "kilit açma önce soruluyor" ($t -match "ayilmaz: kilidi açmayı onayla")
PressButton "ayilmaz: kilidi açmayı onayla"; $t = WaitText 20 "kilit açıldı"; Shot "52c-acildi"; Check "kilit açılıyor" ($t -match "Ayşe Yılmaz: kilit açıldı")
PressButton "Aranacak kullanıcı"; Send "mehmet{ENTER}"; $t = WaitText 20 "Mehmet Demir"; Shot "52d-arama"; Check "kullanıcı aranıp bulunuyor" ($t -match "Mehmet Demir" -and $t -match "Satış" -and $t -notmatch "Ayşe Yılmaz\|")
PressButton "Parolayı sıfırla…"; Check "parola penceresi açılıyor" (WaitTitle 5 "Parolayı sıfırla"); Start-Sleep 1; Send "^a"; Send "Yeni{!}Parola2027"; Shot "52e-parola"
PressButton "Parolayı değiştir"; $t = WaitText 15 "Parola değişti"; Shot "52f-degisti"; Check "parola değişince söyleniyor ve kopyalanabiliyor" ($t -match "Parola değişti. Kapatmadan önce kopyala" -and $t -match "Kopyala"); PressButton "Kapat"; Hover; Tab 6; $t = WaitText 15 "Mehmet Demir: parola değişti"; Start-Sleep 1; $t = Texts; Shot "52g-donus"; Check "ada parolanın değiştiğini yazıyor" ($t -match "Mehmet Demir: parola değişti")
function Bind($password) { try { $e = [System.DirectoryServices.DirectoryEntry]::new("LDAP://localhost:3890/CN=deneme,DC=local", "CN=Mehmet Demir,CN=deneme,DC=local", $password, "ServerBind"); $e.RefreshCache(); "oldu" } catch { $_.Exception.InnerException.Message } }
$old = Bind "Eski!Parola2026"; $new = Bind "Yeni!Parola2027"; Write-Host "eski parola: $old / yeni parola: $new"
# İlk oturumda değiştirilecek parola da reddedilir ama nedeni başkadır; bu yüzden kayda bakılır.
$look = powershell -NoProfile -Command "`$e = New-Object DirectoryServices.DirectoryEntry 'LDAP://localhost:3890/CN=Mehmet Demir,CN=deneme,DC=local'; `$s = New-Object DirectoryServices.DirectorySearcher `$e, '(objectClass=user)', @('pwdLastSet'); `$s.SearchScope = 'Base'; `$s.FindOne().Properties['pwdlastset'][0]"
Write-Host "pwdLastSet: $look"; Check "ilk oturumda değiştirme işaretleniyor" ("$look" -eq "0" -and $t -match "ilk oturumda değiştirilecek")
PressButton "Parolayı sıfırla…"; WaitTitle 5 "Parolayı sıfırla" | Out-Null; Start-Sleep 1; Send "^a"; Send "Son{!}Parola2028"; PressButton "Kullanıcı ilk oturumda parolasını değiştirsin"; PressButton "Parolayı değiştir"; WaitText 15 "Parola değişti" | Out-Null; PressButton "Kapat"; Start-Sleep 2
$new = Bind "Son!Parola2028"; $old = Bind "Yeni!Parola2027"; Write-Host "yeni: $new, eski: $old"; # Server 2025, doğru parolayı da şifresiz bağlantıda kabul etmez ama yanlış paroladan ayrı yanıt verir.
Check "yeni parola geçerli, eskisi değil" ($new -match "^oldu$|more secure authentication" -and $old -match "password is incorrect")
Check "parola ayarlara ve günlüğe yazılmıyor" (-not (Get-ChildItem $data -Recurse -File | Select-String -SimpleMatch "Parola2028", "Parola2027"))
Away; Start-Sleep 2
}
else {
# Ekrandan metin.
$form = Start-Process powershell -PassThru -ArgumentList "-NoProfile", "-WindowStyle", "Hidden", "-Command", "Add-Type -AssemblyName System.Windows.Forms; `$f = New-Object Windows.Forms.Form; `$f.StartPosition = 'Manual'; `$f.Left = 300; `$f.Top = 420; `$f.Width = 460; `$f.Height = 200; `$f.TopMost = `$true; `$l = New-Object Windows.Forms.Label; `$l.Text = 'Fatura toplam' + [char]0x131 + ' 1250 TL' + [char]10 + 'Ikinci satir'; `$l.AutoSize = `$true; `$l.Font = New-Object Drawing.Font 'Segoe UI', 16; `$l.Left = 20; `$l.Top = 20; `$f.Controls.Add(`$l); [void]`$f.ShowDialog()"
Start-Sleep 4; [System.Windows.Forms.Clipboard]::Clear(); Palette "ekrandan metin"; $open = WaitTitle 5 "bölge seç"
[Smoke.Win]::SetCursorPos(310, 455) | Out-Null; Start-Sleep -Milliseconds 300; [Smoke.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); foreach ($i in 1..8) { [Smoke.Win]::SetCursorPos(310 + 54 * $i, 455 + 18 * $i) | Out-Null; Start-Sleep -Milliseconds 40 }; [Smoke.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep 4; $copied = [System.Windows.Forms.Clipboard]::GetText(); $t = Texts; Shot "53a-metin"; Write-Host "okunan: $($copied -replace "`r?`n", ' / ')"
Check "metin için bölge seçiliyor" $open
if ("$ocrState".Trim()) { Check "ekrandaki yazı panoya kopyalanıyor" ($copied -match "Fatura" -and $copied -match "1250" -and $copied -match "satir|satır"); Check "kopyalandığı adada yazıyor" ($t -match "Metin kopyalandı")
  if ($ocrState -match "\btr") { Check "Türkçe harf doğru okunuyor" ($copied -cmatch "toplamı") } }
else { Check "tanıma dili yoksa ada söylüyor" ($t -match "Metin tanıma dili kurulu değil") }
Stop-Process -Id $form.Id -ErrorAction SilentlyContinue
}
}

if (-not $p.HasExited) { Stop-Process -Id $p.Id }
Copy-Item (Join-Path $data "settings.json") $Out
$log = Join-Path $data "error.log"
if (Test-Path $log) { Get-Content $log; Copy-Item $log $Out; Check "hata günlüğü boş" $false }
if ($failures) { throw "Başarısız: $($failures -join ', ')" }
