# Ada ve widget gelişimi (0.2): Tasarım

**Amaç:** E-postanın neden görünmediğini bulup göstermek; adayı gizlenebilir ve daha işlevli yapmak; widget'ları zenginleştirmek.
PixelPerch (MIT) yalnızca özellik örneğidir; kodu kullanılmaz.

**E-posta/bildirim**
- Adı Windows'a kayıtlı olmayan uygulamaların bildirimleri de gösterilir (eskiden atlanıyordu).
- Bildirimler sekmesi: liste, tıklayınca uygulamayı aç, sil, okunmamış sayısı. "Denetle" bir deneme bildirimi yollar ve sorunu
  düz cümleyle söyler (izin, Rahatsız Etmeyin, Windows bildirimleri kapalı, sorun e-posta programında).

**Ada**
- Görünürlük: her zaman / ekranı kaplayan pencerede gizlen / otomatik gizlen. Gizliyken üstte ince çizgi kalır; fare üst
  kenara gelince veya bir olay olunca kendiliğinden çıkar.
- Sekmeler: Ana (kapak, süre çubuğu, ses, zamanlayıcı), Bildirimler, Raf (dosya bırak/sürükle), Pano (son metinler).
- İsteğe bağlı kısayol Ctrl+Shift+Boşluk, Caps Lock uyarısı, boştayken tarih.

**Widget'lar**
- Yeni: Yapılacaklar ("yarın 14:30 toplantı" anlar, zamanı gelince ada tıklanana kadar hatırlatır).
- Takvimde ay gezme; havada saatlik ve 3 günlük tahmin; sistemde pil ve çalışma süresi; çok sayfalı not; boyut seçimi.

**Gizlilik:** Pano geçmişi yalnızca bellektedir, parola yöneticilerinin "kaydetme" işaretine uyar. Raf dosyaları taşımaz, yalnızca yolunu tutar.

**Sonraya kalan PixelPerch özellikleri:** uygulama arama, dock, ekran görüntüsü, dosya dönüştürme, takvim bağlantısı, ekran süresi,
duvar kâğıdı, hızlı ayarlar, şarkı sözü, yapay zekâ sekmesi, dosya önizleme.
