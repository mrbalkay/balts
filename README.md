# Yüzer Ada

Windows 10 ve 11 için ekranın üst ortasında duran yüzer ada ve masaüstü widget'ları.

## Kurulum

`YuzerAda.exe` tek dosyadır, .NET kurulumu istemez. Kalıcı bir klasöre koyup çalıştırın.
Hazır dosya, GitHub'da **Actions → build → YuzerAda-win-x64** altındadır.
İmzalı olmadığı için SmartScreen ilk açılışta uyarabilir.

## Kullanım

- **Ada:** Saati, çalan şarkıyı veya kalan süreyi gösterir; ses, pil ve Caps Lock değişiminde kısa uyarı verir.
  Üzerine gelince altı sekme açılır:
  - **Ana:** albüm kapağı, şarkı çubuğu, ses, 1/3/5/15/25/45 dakikalık geri sayım; sürerken +1/+3/+5 ile süre eklenir. Süre dolunca kısa bir çan sesi çalar.
    Döngü düğmesi **Pomodoro**'yu açar: çalışma ve mola dakikalarını seçip Başlat'a basın; biri bitince diğeri
    kendiliğinden başlar ve siz iptal edene kadar döner. Molada süre yeşil, çalışmada turuncu görünür.
  - **Bildirimler:** son bildirimler. Tıklayınca uygulama açılır, × siler.
  - **Raf:** dosyaları adaya bırakın, sonra istediğiniz yere geri sürükleyin. Dosyalar taşınmaz.
  - **Pano:** kopyaladığınız son 30 metin. Tıklayınca yeniden kopyalanır.
  - **Uygulamalar:** "+ Ekle" ile Başlat menüsünden seçin veya kısayolu bu sekmeye sürükleyin. "Düzenle" kaldırır.
  - **Widget'lar:** Masaüstünde olmayan bütün widget'lar burada açılır; notlar ve yapılacaklar burada da yazılır.
    Adanın dışına sürüklenen widget masaüstüne çıkar, adanın üstüne sürüklenen geri girer. Tepsi menüsünden hepsi birden alınabilir.
- **Gizlenme:** tepsi menüsü → **Ada**. Ada her zaman görünebilir, pencere ekranı kaplayınca gizlenebilir veya
  hep gizli durup yalnızca bir olay olunca çıkabilir. Gizliyken üstte ince bir çizgi kalır; fareyi üst kenara
  götürünce ada açılır. Aynı menüde Ctrl+Shift+Boşluk kısayolu ve tarih gösterimi vardır. Tam ekranda ada hep gizlenir.
- **Adayı taşımak:** Adayı tutup istediğiniz yere, başka ekrana da sürükleyin. Üst ortaya yaklaşınca oturur; tepsi menüsü → Ada → "Adayı üst ortaya al" geri getirir.
- **E-posta:** Ada, açık olan klasik Outlook'a kendisi bağlanır; Windows bildirimi veya izni gerekmez. Gelen Kutusu'na
  düşen e-posta tek satırda görünür, tıklayınca Outlook'ta açılır. Başka klasöre taşınanlar gösterilmez. Rahatsız
  Etmeyin açıkken de görünür (tepsi menüsü → Bildirimler'den kapatılır), tam ekranda görünmez.
  Chrome, yeni Outlook ve diğer programlarda ada Windows bildirimini okur; bildirimler ve Windows izni açık olmalıdır.
  Görünmüyorsa: adanın üzerine gelin → zil → **Denetle**.
- **Widget'lar:** Saat ve takvim, sistem durumu, hava durumu, notlar, yapılacaklar. Boş bir yerinden sürükleyin;
  ekran kenarlarına ve birbirlerine hizalanırlar.
  Her widget'ın kendi rengi vardır; hava durumu kartı havaya göre renklenir. Sistem widget'ı işlemcinin son 80 saniyesini
  çizer, dolmaya yaklaşan bellek ve disk önce turuncu, sonra kırmızı olur. Görünüm yalnızca çizimle yapılır (resim ve
  bulanıklık efekti yok), bu yüzden bellek kullanımını artırmaz.
- **Yapılacaklar:** "yarın 14:30 toplantı", "20 dk sonra çay", "cuma rapor" gibi yazıp Enter'a basın. Saati olan
  işler zamanı gelince adada çıkar ve siz tıklayana kadar durur.
- **Tepsi simgesi (sağ tık):** Bütün seçenekler buradadır: widget'lar, boyut, saydamlık, tema, ada, bildirimler,
  ekran, Windows ile başlatma.

## Veriler

Ayarlar, notlar, yapılacaklar ve raftaki dosyaların yolları `%LocalAppData%\YuzerAda\settings.json` içinde kalır, hatalar aynı klasördeki
`error.log` dosyasına yazılır. Outlook'tan yalnızca gönderen, konu ve tarih okunur. Bildirim ve e-posta içerikleri diske yazılmaz ve bir yere gönderilmez;
yalnızca bildirim gönderen uygulamaların adı ayarlarda tutulur.
Pano geçmişi yalnızca bellektedir, uygulama kapanınca silinir; parola yöneticilerinin gizli işaretlediği metinler alınmaz.
İnternete yalnızca hava durumu widget'ı çıkar; aranan şehir adı ve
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

CI açılışı, widget'ları, bildirimleri, otomatik gizlenmeyi, dosya bırakmayı, hatırlatmayı, tam ekranda gizlenmeyi, "Masaüstünü göster"i ve boştaki işlemci kullanımını denetler. Şunlar gerçek bilgisayarda denenmeli:

- [ ] Spotify veya tarayıcıda müzik: şarkı adı, kapak, çubuktan ileri sarma, oynat/duraklat, ileri/geri, ses çubuğu
- [ ] Ses tuşları ve sessize alma; USB/Bluetooth kulaklığı birkaç kez takıp çıkarma
- [ ] E-posta programından gerçek e-posta: klasik Outlook, yeni Outlook
- [ ] Şarj takıp çıkarma
- [ ] Tam ekran oyun, video ve PowerPoint sunumu
- [ ] İkinci monitör: ada ekranı seçimi, widget taşıma, monitörü çıkarıp takma
- [ ] %125 ve %150 ölçek
- [ ] Çalışırken ölçeği değiştirme: ada ortada, widget'lar ekranda kalmalı
- [ ] Zamanlayıcı çalışırken uyku ve uyanma; kilit ekranından sonra "Süre doldu" görünmeli
- [ ] Widget kilidi, tema ve saydamlık değişimi
- [ ] Windows ile başlat, bilgisayarı yeniden başlatma: tepsi simgesi gelmeli
- [ ] Raftan Gezgin'e ve e-postaya dosya sürükleme
- [ ] Bildirime tıklayınca doğru uygulama açılmalı
- [ ] Pilli bilgisayarda sistem widget'ındaki pil satırı
