# Duman testi: bir tuşu (varsayılan Ctrl+Alt+Boşluk) başka bir program gibi tutar.
param([uint32]$Mods = 3, [uint32]$Vk = 0x20, [string]$Ready)
Add-Type -Namespace Hold -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool RegisterHotKey(System.IntPtr h, int id, uint mods, uint key);'
Add-Type -AssemblyName System.Windows.Forms; $form = New-Object System.Windows.Forms.Form; $h = $form.Handle # Greenshot gibi pencere üzerinden.
[Hold.Win]::RegisterHotKey($h, 1, $Mods, $Vk) | Tee-Object -Variable held
if ($Ready) { "$held" | Set-Content $Ready }
if ($Mods -eq 0) { "shift: $([Hold.Win]::RegisterHotKey($h, 2, 4, $Vk))" }
Start-Sleep 600
