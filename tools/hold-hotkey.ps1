# Duman testi: Ctrl+Alt+Boşluk'u başka bir program gibi tutar.
Add-Type -Namespace Hold -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool RegisterHotKey(System.IntPtr h, int id, uint mods, uint key);'
[Hold.Win]::RegisterHotKey([IntPtr]::Zero, 1, 3, 0x20)
Start-Sleep 600
