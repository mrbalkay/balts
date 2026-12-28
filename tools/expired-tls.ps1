# Süresi üç gün önce dolmuş sertifikayla TLS sunucusu; bitiş haberi internetteki bir siteye bağlı kalmadan denenir.
param([int]$Port)
$request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new("CN=localhost", [System.Security.Cryptography.RSACng]::new(2048),
  [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
$made = $request.CreateSelfSigned([DateTimeOffset]::Now.AddDays(-60), [DateTimeOffset]::Now.AddDays(-3))
# Windows'un TLS'i anahtarı bellekten kullanamaz; PFX olarak geri okununca kullanır.
$cert = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($made.Export("Pfx", "deneme"), "deneme")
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
