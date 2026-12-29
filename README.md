# Yüzer Ada

Windows 10 ve 11 için ekranın üst ortasında duran yüzer ada ve masaüstü widget'ları.

## Kurulum

`YuzerAda.exe` tek dosyadır, .NET kurulumu istemez. Kalıcı bir klasöre koyup çalıştırın.
Hazır dosya, GitHub'da **Releases** sayfasındaki son sürümdedir. Yeni sürüm çıkınca ada haber verir; habere tıklayıp onaylayınca kendini günceller.
İmzalı olmadığı için SmartScreen ilk açılışta uyarabilir.

## Kullanım

- **Ada:** Saati, çalan şarkıyı veya kalan süreyi gösterir; ses, pil ve Caps Lock değişiminde kısa uyarı verir.
  Üzerine gelince sekiz sekme açılır:
  - **Ana:** albüm kapağı, şarkı çubuğu, ses, 1/3/5/15/25/45 dakikalık geri sayım; sürerken +1/+3/+5 ile süre eklenir. Süre dolunca kısa bir çan sesi çalar.
    Döngü düğmesi **Pomodoro**'yu açar: çalışma ve mola dakikalarını seçip Başlat'a basın; biri bitince diğeri
    kendiliğinden başlar ve siz iptal edene kadar döner. Molada süre yeşil, çalışmada turuncu görünür.
    Sonuna kadar süren çalışma turları sayılır; bugünün ve haftanın toplamı aynı yerde görünür.
  - **Bildirimler:** son bildirimler. Tıklayınca uygulama açılır, × siler.
  - **Raf:** dosyaları adaya bırakın, sonra istediğiniz yere geri sürükleyin. Dosyalar taşınmaz.
  - **Pano:** kopyaladığınız son 30 metin. Tıklayınca yeniden kopyalanır.
  - **Araçlar:** BT yöneticileri için on dört bölüm (aşağıda).
  - **Uygulamalar:** "+ Ekle" ile Başlat menüsünden seçin veya kısayolu bu sekmeye sürükleyin. "Düzenle" kaldırır.
  - **Widget'lar:** Masaüstünde olmayan bütün widget'lar burada açılır; notlar ve yapılacaklar burada da yazılır.
    Adanın dışına sürüklenen widget masaüstüne çıkar, adanın üstüne sürüklenen geri girer. Tepsi menüsünden hepsi birden alınabilir.
  - **Denetim:** ses, mikrofon, parlaklık (aşağıda).
- **Görünüm:** Tepsi → **Görünümü düzenle…**, adanın üst şeridine sağ tık ya da paletten "görünüm". Değişiklikler hemen görünür ve saklanır:
  - Hazır görünümler; kendi renklerinizi de adıyla saklayabilirsiniz (sağ tık siler).
  - Ada zemini, vurgu ve widget zemini: örneklerden seçin, renk kodunu yazın ya da renge tıklayıp karıştırın.
    Yazılar seçilen zeminde okunacak biçimde kendiliğinden açılır ya da koyulur.
  - Yazı tipi: bilgisayarda kurulu olanlardan. Ada ve widget'ların hepsinde değişir.
  - Adanın boyutu (%80-150), zeminin saydamlığı, köşelerin yuvarlaklığı ve kapalı adada saatin yanında nelerin çıkacağı.
  - Sekmelerin sırası ve hangilerinin görüneceği. Ada, sıradaki ilk sekmeyle açılır.
- **Gökkuşağı:** Uyarı, bildirim ya da e-posta gelince adanın çevresinde gökkuşağı parlayıp söner. Görünüm penceresindeki
  **Bildirim gelince gökkuşağı parlasın** ile kapanır. Ses düzeyi ve ekran görüntüsü onayı gibi kendi yaptıklarınızda parlamaz.
- **Canlı etkinlikler:** Geri sayım ile şarkı aynı anda sürerken biri adada, öbürü yanındaki kabarcıkta durur. Kabarcığa
  tıklayınca yer değiştirirler.
- **Denetim merkezi:** Adanın son sekmesi. Ses, mikrofon ve ekran parlaklığı; altında o an mikrofonu ya da kamerayı
  kullanan programlar. Kullanım sürerken kapalı adada turuncu (mikrofon) ya da yeşil (kamera) nokta yanar.
  - Mikrofon **Ctrl+Alt+F9** ile her programda birden kapanır ve açılır; kapalıyken adada kırmızı simge durur.
  - Dış ekranın parlaklığı, ekran DDC/CI destekliyorsa ve menüsünde açıksa değişir.
- **Gizlenme:** tepsi menüsü → **Ada**. Ada her zaman görünebilir, pencere ekranı kaplayınca gizlenebilir veya
  hep gizli durup yalnızca bir olay olunca çıkabilir. Gizliyken üstte ince bir çizgi kalır; fareyi üst kenara
  götürünce ada açılır. Aynı menüde tarih gösterimi vardır; adayı tuşla açmak için Kısayol tuşları penceresinden bir tuş atayın. Tam ekranda ada hep gizlenir.
- **Adayı taşımak:** Adayı tutup istediğiniz yere, başka ekrana da sürükleyin. Üst ortaya yaklaşınca oturur; tepsi menüsü → Ada → "Adayı üst ortaya al" geri getirir.
- **E-posta:** Ada, açık olan klasik Outlook'a kendisi bağlanır; Windows bildirimi veya izni gerekmez. Gelen Kutusu'na
  düşen e-posta tek satırda görünür, tıklayınca Outlook'ta açılır. Başka klasöre taşınanlar gösterilmez. Rahatsız
  Etmeyin açıkken de görünür (tepsi menüsü → Bildirimler'den kapatılır), tam ekranda görünmez.
  Chrome, yeni Outlook ve diğer programlarda ada Windows bildirimini okur; bildirimler ve Windows izni açık olmalıdır.
  Görünmüyorsa: adanın üzerine gelin → zil → **Denetle**.
- **Takvim:** Klasik Outlook açıkken randevular okunur. Başlamadan 10 dakika önce ve başlarken ada haber verir, dar adada
  kalan dakika durur; tıklayınca randevu Outlook'ta açılır. Sıradaki randevu Ana sekmede, gelecek yedi gün Takvim
  widget'ında görünür. Süre tepsi menüsü → Bildirimler'den değişir. Yeni Outlook takvimini başka programlara açmaz.
- **Widget'lar:** Saat ve takvim, sistem durumu, hava durumu, notlar, yapılacaklar, Outlook takvimi, dünya saatleri, döviz ve altın. Boş bir yerinden sürükleyin;
  ekran kenarlarına ve birbirlerine hizalanırlar.
  Her widget'ın kendi rengi vardır; hava durumu kartı havaya göre renklenir. Sistem widget'ı işlemcinin son 80 saniyesini
  çizer, dolmaya yaklaşan bellek ve disk önce turuncu, sonra kırmızı olur. Görünüm yalnızca çizimle yapılır (resim ve
  bulanıklık efekti yok), bu yüzden bellek kullanımını artırmaz.
- **Dünya saatleri:** Seçtiğiniz şehirlerin saati ve buraya göre farkı. "Seç" ile 64 şehirden en çok 12'si eklenir.
- **Döviz ve altın:** TCMB'nin gösterge döviz satış kurları ve önceki iş gününe göre değişimi. Altın, uluslararası ons
  fiyatının TCMB dolar kuruyla karşılığıdır; kuyumcu ve banka fiyatından farklıdır. "Seç" ile 23 seçenekten istedikleriniz gösterilir.
- **Yapılacaklar:** "yarın 14:30 toplantı", "20 dk sonra çay", "cuma rapor" gibi yazıp Enter'a basın. Saati olan
  işler zamanı gelince adada çıkar ve siz tıklayana kadar durur.
- **Araçlar sekmesi:**
  - **Sunucular:** İzlenecek adresi yazıp Enter'a basın: `192.168.1.1` (ping), `sunucu:3389` (port),
    `https://site.com` (web). Ad vermek için `Yazıcı = 192.168.1.50` yazın. Adresler arka planda 30 saniyede bir
    yoklanır (sıklık tepsi menüsünden değişir). Art arda iki yoklama yanıtsız kalırsa ada haber verir, dar adada
    kırmızı sayı durur; sunucu dönünce yine haber verir. En çok 30 adres izlenir.
    Satıra tıklayınca sunucunun **web arayüzü** tarayıcıda açılır: site adresi doğrudan, diğerlerinde yazdığınız port,
    443, 80 ve sık kullanılan yönetim portları denenip yanıt veren açılır. Arayüzü başka bir porttaysa adresi
    `sunucu:9000` gibi portuyla ekleyin. Sağ tık adresi kopyalar, uzak masaüstü ya da SSH ile bağlanır.
    Satırdaki grafik düğmesi sunucunun **geçmişini** açar: 24 saat, 7 ve 30 günlük erişim yüzdesi, saat ve gün şeritleri, ortalama
    yanıt süresi ve kesintiler. **Rapor** bütün sunucuların son 30 gününü yazdırılabilir bir sayfaya yazar. Yalnızca ada açıkken geçen süre sayılır.
  - **Süreler:** SSL sertifikası ve alan adı bitişleri. `site.com` ya da `posta.site.com:993` yazıp Enter'a basın; Sunucular'daki
    https sitelerinin sertifikası kendiliğinden izlenir. Günde iki kez denetlenir; bitişe 30, 14, 7, 3, 1 gün kala ve
    bittiğinde ada haber verir.
  - **Windows:** Bu bilgisayarın seçtiğiniz hizmetleri ve olay günlüğü. Hizmet durunca ve dönünce ada haber verir; satırdaki
    düğme hizmeti başlatır ya da yeniden başlatır (Windows onay sorar). Disk, dosya sistemi, donanım hatası, beklenmedik
    kapanma ve çöken hizmet gibi önemli kayıtlar adada çıkar. Tepsi → Araçlar'dan kapatılabilir ya da bütün hatalara genişletilebilir.
  - **Ağ:** Ping, DNS, port denetimi (`sunucu:80,443`; port yazılmazsa sık kullanılanlar), yol izleme, bu
    bilgisayarın IP bilgisi ve dış IP. Sonuç tek tıkla kopyalanır.
  - **Komutlar:** Hizmetler, Olay Görüntüleyicisi, Görev Yöneticisi, Aygıt Yöneticisi gibi 22 yönetim aracı hazır
    gelir. **+ Ekle** ile kendi programınızı, betiğinizi ya da RDP dosyanızı ekleyin; "Yönetici olarak çalıştır"
    seçilirse Windows onay sorar.
  - **Süreçler:** En çok işlemci ya da bellek kullanan 15 program, iki saniyede bir yenilenir. × ve ardından ✓ programı
    sonlandırır (kaydedilmemiş iş kaybolur). Windows'un kendi süreçleri sonlandırılamaz; satıra tıklayınca Görev Yöneticisi açılır.
  - **Metinler:** Sık yazdığınız metinler; tıklayınca kopyalanır, paletten adıyla bulunur, kısayol tuşu atanabilir.
    `{tarih}` ve `{saat}` kopyalandığı andaki değerle yazılır.
  - **Parola:** 6-64 karakterlik rastgele parola. Kaydedilmez; kopyalandığında pano geçmişine alınmaz.
  - **Alt ağ:** `192.168.1.10/24` ya da `10.0.0.5 255.255.252.0` yazın; ağ, maske, yayın adresi, aralık ve cihaz sayısı çıkar.
  - **Uyandır:** Kapalı bilgisayarı ağdan açar (Wake-on-LAN). `NAS = 00:11:22:33:44:55` ya da cihaz açıkken
    `NAS = 192.168.1.20` yazıp ekleyin, sonra satırına tıklayın. Cihazda Wake-on-LAN açık olmalıdır; aynı yerel ağda çalışır.
  - **Bağlan:** Uzak masaüstü ve SSH bağlantıları (`Muhasebe = 10.0.0.5`, `Web = root@10.0.0.8:2222`). Satıra tıklayınca, paletten
    adıyla ya da atadığınız tuşla açılır. Parola adada tutulmaz: uzak masaüstünde Windows sorar ve isterseniz kendisi hatırlar.
  - **Sağlık:** Windows sunucularının disk doluluğu, belleği ve durmuş otomatik hizmetleri on dakikada bir okunur; disk seçtiğiniz
    sınırı (%80-95) geçince ada haber verir. Oturum açtığınız hesabın o sunucuda yönetici olması ve sunucuda uzaktan yönetimin (WinRM)
    açık olması gerekir. Bu bilgisayar için `localhost` yazın.
  - **Ekran:** Ekran görüntüsü (aşağıda).
- **Active Directory:** Araçlar → **AD**. Kullanıcı bulur, kilitli hesapları listeler, kilit açar, parola sıfırlar.
  - Kendi Windows oturumunuzun yetkisi kullanılır; ad ve parola sorulmaz. Her değişiklik önce sorulur.
  - Yeni parola hiçbir yere yazılmaz; kopyalanınca pano geçmişine girmez.
  - Başka bir etki alanı ya da sunucu için `settings.json` içindeki `Tools.DirectoryServer` değerine adını yazın.
- **Ekran görüntüsü:** Greenshot'taki gibi çalışır.

  | Tuş | Ne çeker |
  | --- | --- |
  | PrintScreen | Sürükleyince bölge, tıklayınca farenin altındaki pencere |
  | Alt+PrintScreen | Etkin pencere |
  | Ctrl+PrintScreen | Farenin bulunduğu ekran |
  | Shift+PrintScreen | Son seçilen bölge |

  Tuşlar **Kısayol tuşları…** penceresinden değişir. Tuş başka bir programdaysa ada bölge seçmeye boş bir tuş bulup haber verir. Bazı Windows sürümleri PrintScreen'i iki programa birden verir; Greenshot da açıksa birinin tuşunu değiştirin.
  Çekimden sonra düzenleyici açılır ya da görüntü doğrudan kopyalanır, kaydedilir. Düzenleyicide ok, çerçeve, daire, çizgi, kalem,
  vurgu, yazı, numara, gizleme (kareleme) ve kırpma vardır; sonuç kopyalanır, kaydedilir, yazdırılır ya da Outlook'ta yeni e-postaya eklenir.
  Windows 11'de PrintScreen Ekran Alıntısı Aracı'nı açıyorsa Ayarlar → Erişilebilirlik → Klavye'den o seçeneği kapatın.
- **Ekrandan metin kopyalama:** Tepsi → Ekran görüntüsü → **Metin kopyala** ya da paletten "metin". Seçtiğiniz bölgedeki yazı
  panoya kopyalanır. Windows'un kendi tanıyıcısı kullanılır, internete bir şey gönderilmez. Türkçe harfler için
  Windows'ta Türkçe dil paketinin "Optik karakter tanıma" özelliği kurulu olmalıdır.
- **Ayar yedeği:** Tepsi → **Ayar yedeği**. Bütün ayarlar, notlar ve listeler tek dosyaya yazılır; başka bilgisayarda geri yüklenir.
  Yedek şifreli değildir. Geri yüklemeden önceki hâl `settings.onceki.json` adıyla saklanır.
- **Güncelleme:** Tepsi → **Güncelleme**. Günde bir kez denetlenir, sormadan hiçbir şey kurulmaz.
- **Komut paleti (Ctrl+Alt+Boşluk):** Bu tuşu başka bir program kullanıyorsa ada açılışta boş bir tuş
  (önce Ctrl+Alt+Shift+Boşluk) seçip haber verir; haber siz tıklayana kadar durur. Ekranın ortasında bir arama kutusu açar. Yazdıkça komutlar, uygulama
  kısayolları, izlenen sunucular ve ada eylemleri süzülür ("gor yon" → Görev Yöneticisi); Enter çalıştırır.
  Doğrudan komut da yazılır: `25 dk` geri sayım başlatır, `not: …` not ekler, `yap: yarın 14:30 toplantı`
  yapılacak ekler, `ping sunucu`, `dns site.com`, `port sunucu:443`, `tracert sunucu` sonucu Araçlar sekmesinde gösterir.
- **Kısayol tuşları:** Tepsi → Araçlar → **Kısayol tuşları…** penceresinde her eyleme, hızlı komuta ve uygulama
  kısayoluna tuş atanır: satıra tıklayıp tuşlara basın. Başka bir programın kullandığı tuş atanmaz, nedeni
  yazılır. Türkçe klavyede Ctrl+Alt, AltGr ile aynıdır; `@ € ~` gibi karakterleri veren tuşlarda pencere uyarır.
- **Tepsi simgesi (sağ tık):** Bütün seçenekler buradadır: widget'lar, boyut, saydamlık, tema, ada, bildirimler,
  araçlar, ekran, Windows ile başlatma.

## Veriler

Ayarlar, notlar, yapılacaklar ve raftaki dosyaların yolları `%LocalAppData%\YuzerAda\settings.json` içinde kalır; hazır metinler, uyandırılacak cihazlar ve Pomodoro sayıları da oradadır. Dosya şifreli değildir, hazır metinlere parola yazmayın. Hatalar aynı klasördeki
`error.log` dosyasına yazılır. Outlook'tan e-postanın göndereni, konusu ve tarihi, randevunun konusu, saati ve yeri okunur; metinleri okunmaz. Bildirim ve e-posta içerikleri diske yazılmaz ve bir yere gönderilmez;
yalnızca bildirim gönderen uygulamaların adı ayarlarda tutulur.
Pano geçmişi yalnızca bellektedir, uygulama kapanınca silinir; parola yöneticilerinin gizli işaretlediği metinler alınmaz.
İzlenen adreslere yalnızca yoklama gider (ping, bağlantı denemesi ya da sayfa isteği); içerik okunmaz, sertifika
denetlenmez. Süreler bölümüne eklediğiniz adresin
alan adı, bitiş tarihi için ilgili kayıt kuruluşuna (RDAP veya WHOIS, 43. port) sorulur; iç ağ adları sorulmaz.
"Dış IP" düğmesine bastığınızda [ipify](https://www.ipify.org)'a tek bir istek gider.
Döviz ve altın widget'ı açıkken [TCMB](https://www.tcmb.gov.tr)'nin kur listesi, altın seçiliyse [gold-api.com](https://gold-api.com)'un
ons fiyatı okunur; sizinle ilgili bir bilgi gönderilmez.
Sunucu geçmişi aynı klasördeki `gecmis.json` dosyasındadır ve 30 günden eskisi silinir. Sunucu sağlığı kendi hesabınızla
yalnızca eklediğiniz sunuculardan okunur. Ekran görüntüleri yalnızca seçtiğiniz klasöre yazılır, bir yere gönderilmez.
Güncelleme için günde bir kez GitHub'dan son sürümün numarası okunur; tepsi menüsünden kapatılır. İndirilen dosya, GitHub'ın yayımladığı SHA-256 özetiyle karşılaştırılmadan çalıştırılmaz.
Bunların dışında internete yalnızca hava durumu widget'ı çıkar; aranan şehir adı ve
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
- [ ] Görünüm penceresinde renk karıştırma, büyütülmüş adayı sürükleyip kenara bırakma, büyük adada otomatik gizlenme
- [ ] Windows ile başlat, bilgisayarı yeniden başlatma: tepsi simgesi gelmeli
- [ ] Raftan Gezgin'e ve e-postaya dosya sürükleme
- [ ] Bildirime tıklayınca doğru uygulama açılmalı
- [ ] Gerçek bir bilgisayarı ağdan uyandırma; Ctrl+Alt+Boşluk başka programdayken açılış
- [ ] Kendi sunucularınızda Sağlık bölümü (etki alanı hesabı, WinRM); uzak masaüstü ve SSH ile gerçek oturum
- [ ] Ekran görüntüsü: iki monitör ve farklı ölçekler, PrintScreen'in Windows 11 aracıyla çakışması, Outlook'a ekleme, yazdırma
- [ ] Pilli bilgisayarda sistem widget'ındaki pil satırı
