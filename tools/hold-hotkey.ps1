# Duman testi: bir tuşu (varsayılan Ctrl+Alt+Boşluk) başka bir program gibi tutar.
param([uint32]$Mods = 3, [uint32]$Vk = 0x20, [string]$Ready)
Add-Type -Namespace Hold -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool RegisterHotKey(System.IntPtr h, int id, uint mods, uint key);'
[Hold.Win]::RegisterHotKey([IntPtr]::Zero, 1, $Mods, $Vk) | Tee-Object -Variable held
if ($Ready) { "$held" | Set-Content $Ready }
if ($Mods -eq 0) { "shift: $([Hold.Win]::RegisterHotKey([IntPtr]::Zero, 2, 4, $Vk))" }
Start-Sleep 600
