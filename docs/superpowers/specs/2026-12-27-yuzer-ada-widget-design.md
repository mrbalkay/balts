# Windows Yüzer Ada ve Widget'lar: Tasarım

Durum: onaylandı (2026-12-27)

## Amaç

Windows'ta sık bakılan bilgiyi (saat, müzik, zamanlayıcı, sistem durumu, hava,
notlar) pencere değiştirmeden göstermek. Varsayım: kişisel kullanım. Hedef kitle
henüz belirtilmedi; şirket içi dağıtım veya satış bu sürümün kapsamında değil.

## İlk sürüm

**Ada**
- Üst ortada, hep üstte duran siyah hap; boştayken saati gösterir.
- Müzik çalınca şarkıyı, zamanlayıcı kurulunca kalan süreyi gösterir.
- Üzerine gelince büyür; müzik ve zamanlayıcı kontrolleri açılır.
- Kısa uyarılar (ses, pil/şarj) birkaç saniye öne çıkar, sonra önceki içerik döner.
- Tam ekran uygulama, video veya sunumda gizlenir.

**Widget'lar**
- Saat/takvim, sistem durumu (CPU, RAM, disk, ağ), hava durumu, notlar.
- Sürüklenir, kenarlara hizalanır, kilitlenir, yerini hatırlar.

**Yönetim**
- Tepsi simgesi: widget ekleme/kaldırma, açık/koyu tema, saydamlık, monitör
  seçimi, Windows ile başlatma, çıkış.

## Kısıtlar

- Windows 10 ve 11, Türkçe arayüz.
- Hesap yok; veriler bilgisayarda kalır. İnternete yalnızca hava durumu çıkar.
- Geliştirme ortamı Linux: derleme ve mantık testleri burada, görünüm ve Windows
  davranışı gerçek Windows'ta doğrulanır.

## Kapsam dışı

- Sonraki sürüm: toplantı/takvim hesabı, döviz, dosya rafı, bildirim okuma
  (kullanıcı izni ve MSIX paketi gerektirir).
- Lisanslama, otomatik güncelleme, merkezi yönetim.

## Olmaması gerekenler

- Odağı çalan, oyun veya sunumun üstüne çıkan ada.
- Boştayken fark edilir işlemci tüketimi.
- Ekran düzeni değişince ekran dışında kalan widget.

## Yaklaşımlar

- **C# + WPF, .NET 10 (seçilen):** Windows API'lerine doğrudan erişim, saydam ve
  hep üstte pencerelerde olgun.
- **WinUI 3:** Windows 11 görünümü hazır; bu tür pencerelerde daha çok uğraş.
- **Tauri:** esnek arayüz; her Windows özelliği için köprü kodu gerekir.

## Uygulayana bırakılanlar

Animasyon süreleri, renk tonları, dosya biçimi, hava durumu sağlayıcısı (API
anahtarı istemeyen biri tercih edilir) ve proje içi kod düzeni.
