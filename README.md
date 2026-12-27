# Yüzer Ada

Windows 10 ve 11 için ekranın üst ortasında duran yüzer ada ve masaüstü widget'ları.

## Kurulum

`YuzerAda.exe` tek dosyadır, .NET kurulumu istemez. Kalıcı bir klasöre koyup çalıştırın.
Hazır dosya, GitHub'da **Actions → build → YuzerAda-win-x64** altındadır.
İmzalı olmadığı için SmartScreen ilk açılışta uyarabilir.

## Kullanım

- **Ada:** Saati, çalan şarkıyı veya kalan süreyi gösterir. Üzerine gelince müzik düğmeleri ve
  5/15/25 dakikalık zamanlayıcı açılır. "Süre doldu" yazısı, siz adanın üzerine gelip okuyana kadar kalır. Ses ve pil değişimlerinde kısa uyarı verir. Tam ekranda gizlenir.
- **Bildirimler:** Yeni e-posta veya mesajda gönderen ve konu 5 saniye görünür. Fare üzerindeyken açık kalır,
  tıklayınca kapanır. Windows izni gerekir: tepsi menüsü → **Bildirimler → İzin ver**. Aynı menüden uygulama
  seçebilir veya yalnızca göndereni gösterebilirsiniz. Posta programının Windows bildirimleri açık olmalıdır.
- **Widget'lar:** Saat ve takvim, sistem durumu, hava durumu, notlar. Boş bir yerinden sürükleyin;
  ekran kenarlarına ve birbirlerine hizalanırlar. Hava durumunda şehir adına tıklayıp şehri değiştirin.
- **Tepsi simgesi (sağ tık):** Widget'ları açma/kapama, kilit, tema, saydamlık, adanın ekranı,
  Windows ile başlatma, çıkış.

## Veriler

Ayarlar ve notlar `%LocalAppData%\YuzerAda\settings.json` içinde kalır, hatalar aynı klasördeki
`error.log` dosyasına yazılır. Bildirim içerikleri diske yazılmaz ve bir yere gönderilmez;
yalnızca bildirim gönderen uygulamaların adı ayarlarda tutulur. İnternete yalnızca hava durumu widget'ı çıkar; aranan şehir adı ve
koordinatları [Open-Meteo](https://open-meteo.com)'ya gönderilir. Open-Meteo'nun ücretsiz sürümü ticari
olmayan kullanım içindir (veriler CC BY 4.0).

## Geliştirme

.NET 10 SDK gerekir. Linux ve macOS'ta da derlenir, yalnızca Windows'ta çalışır.

```bash
dotnet test tests/YuzerAda.Core.Tests
dotnet build YuzerAda.slnx
dotnet publish src/YuzerAda.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

`YuzerAda.Core` kuralları içerir ve testlidir; `YuzerAda.App` Windows ile konuşur ve ekrana çizer.

## Elle denetim listesi

CI açılışı, dört widget'ı, tam ekranda gizlenmeyi, "Masaüstünü göster"i ve boştaki işlemci kullanımını denetler. Şunlar gerçek bilgisayarda denenmeli:

- [ ] Spotify veya tarayıcıda müzik: şarkı adı, oynat/duraklat, ileri/geri
- [ ] Ses tuşları ve sessize alma; USB/Bluetooth kulaklığı birkaç kez takıp çıkarma
- [ ] E-posta programından gerçek bildirim: gönderen, konu; Rahatsız Etmeyin açıkken görünmemeli
- [ ] Şarj takıp çıkarma
- [ ] Tam ekran oyun, video ve PowerPoint sunumu
- [ ] İkinci monitör: ada ekranı seçimi, widget taşıma, monitörü çıkarıp takma
- [ ] %125 ve %150 ölçek
- [ ] Çalışırken ölçeği değiştirme: ada ortada, widget'lar ekranda kalmalı
- [ ] Zamanlayıcı çalışırken uyku ve uyanma; kilit ekranından sonra "Süre doldu" görünmeli
- [ ] Widget kilidi, tema ve saydamlık değişimi
- [ ] Windows ile başlat, bilgisayarı yeniden başlatma: tepsi simgesi gelmeli
