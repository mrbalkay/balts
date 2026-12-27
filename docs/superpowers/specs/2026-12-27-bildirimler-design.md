# Adada bildirimler: Tasarım

**Amaç:** Yeni e-posta (ve WhatsApp, Teams gibi uygulamaların mesajları) gelince göndereni ve konuyu adada göstermek.

**Davranış**
- Yeni bildirimde ada 5 saniye genişler: uygulama, gönderen, konu. Fare üzerindeyken açık kalır, tıklayınca kapanır.
- Açılıştan önceki bildirimler gösterilmez. Aynı anda çok gelirse en yeni 3'ü sırayla gösterilir.
- Tam ekranda ve Rahatsız Etmeyin açıkken gösterilmez (ikincisi yalnızca destekleyen Windows 11 sürümlerinde algılanır).
- Tepsi menüsü: aç/kapat, yalnızca gönderen, uygulama bazında seçim, izin yoksa Windows ayarına kısayol.
- İzni yalnızca kullanıcı verir; uygulama izin ayarını kendisi değiştirmez.
- Bildirim içeriği diske yazılmaz ve ağa gönderilmez. Yalnızca görülen uygulamaların adı ayarlarda tutulur.

**Yaklaşımlar**
- **Windows bildirimlerini okumak (seçilen):** her uygulamayla çalışır, şifre istemez.
- Klasik Outlook'a bağlanmak: yalnızca o programda çalışır.
- Posta hesabına bağlanmak: hesap bilgisi saklamak gerekir.

**Ölçülen kısıt (Windows Server 2025, CI):** Paketsiz `.exe`, izin açıkken `GetNotificationsAsync` ile okuyabiliyor;
`NotificationChanged` olayı 0x80070490 veriyor. Bu yüzden MSIX yok, 2 saniyede bir yoklama var.
