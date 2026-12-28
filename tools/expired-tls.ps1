# Süresi üç gün önce dolmuş sertifikayla TLS sunucusu; bitiş haberi internetteki bir siteye bağlı kalmadan denenir.
param([int]$Port)
$cert = New-SelfSignedCertificate -DnsName "localhost" -CertStoreLocation "Cert:\CurrentUser\My" -NotBefore (Get-Date).AddDays(-60) -NotAfter (Get-Date).AddDays(-3)
$listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Port); $listener.Start()
Write-Output "hazır"
while ($true) {
  $client = $listener.AcceptTcpClient()
  try {
    $tls = [System.Net.Security.SslStream]::new($client.GetStream())
    $tls.AuthenticateAsServer($cert, $false, [System.Security.Authentication.SslProtocols]::Tls12, $false)
    $tls.ReadByte() | Out-Null
  } catch { Write-Output $_.Exception.Message } finally { $client.Dispose() }
}
