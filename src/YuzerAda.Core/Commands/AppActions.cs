namespace YuzerAda.Core.Commands;

/// <summary>
/// Uygulamanın kendi yapabildiği iş; palette görünür, Bindable ise genel kısayola bağlanabilir.
/// Keywords: aramada başlığa ek olarak bakılan sözcükler.
/// </summary>
public sealed record AppAction(string Id, string Title, string Keywords = "", string DefaultHotkey = "", bool Bindable = true);

public static class AppActions
{
    private const string TimerKeywords = "zamanlayıcı sayaç timer countdown";
    private const string ShotKeywords = "resim kırp greenshot screenshot capture";

    public static IReadOnlyList<AppAction> All { get; } =
    [
        new("island", "Adayı aç / kapat", "göster gizle island toggle"),
        new("palette", "Komut paleti", "ara arama palette search", "Ctrl+Alt+Space"),
        new("pomodoro", "Pomodoro'yu başlat / durdur", "çalışma mola odak focus"),
        new("timer:1", "Geri sayım: 1 dk", TimerKeywords),
        new("timer:3", "Geri sayım: 3 dk", TimerKeywords),
        new("timer:5", "Geri sayım: 5 dk", TimerKeywords),
        new("timer:15", "Geri sayım: 15 dk", TimerKeywords),
        new("timer:25", "Geri sayım: 25 dk", TimerKeywords),
        new("timer:stop", "Geri sayımı iptal et", "zamanlayıcı sayaç durdur timer stop"),
        new("note", "Not ekle…", "yeni yaz note"),
        new("todo", "Yapılacak ekle…", "görev hatırlatma todo task"),
        new("tab:home", "Ana sekme", "anasayfa giriş home"),
        new("tab:notifications", "Bildirimler", "uyarı notifications"),
        new("tab:shelf", "Raf", "dosya bırak shelf"),
        new("tab:clipboard", "Pano geçmişi", "kopyala yapıştır clipboard"),
        new("tab:apps", "Uygulamalar", "program kısayol apps"),
        new("tab:widgets", "Widget'lar", "masaüstü araç gadget"),
        new("tab:tools", "Araçlar", "bt tools"),
        new("tab:control", "Denetim merkezi", "ses parlaklık mikrofon kamera control"),
        new("mic", "Mikrofonu kapat / aç", "sustur sessiz mute microphone", "Ctrl+Alt+F9"),
        new("tools:servers", "Sunucu izleme", "servis monitor server"),
        new("tools:expiry", "SSL ve alan adı süreleri", "sertifika certificate domain bitiş expiry"),
        new("tools:windows", "Windows hizmetleri ve olaylar", "servis service event log günlük"),
        new("tools:processes", "Süreçler: işlemci ve bellek", "program sonlandır process task kill"),
        new("tools:network", "Ağ araçları", "ping dns port tracert network"),
        new("tools:commands", "Hızlı komutlar", "yönetim araç commands"),
        new("tools:snippets", "Hazır metinler", "şablon kopyala snippet text"),
        new("tools:password", "Parola üret", "şifre password"),
        new("tools:subnet", "Alt ağ hesapla", "maske ip cidr subnet"),
        new("tools:wake", "Bilgisayar uyandır (Wake-on-LAN)", "wol mac ağdan aç"),
        new("watch:check", "Sunucuları şimdi denetle", "yokla yenile kontrol check"),
        new("tools:remote", "Uzak bağlantılar (RDP, SSH)", "uzak masaüstü bağlan remote desktop"),
        new("tools:health", "Sunucu sağlığı: disk, bellek, hizmet", "doluluk winrm health"),
        new("tools:directory", "Active Directory: kullanıcı, kilit, parola", "ad domain etki hesap unlock"),
        new("shot:text", "Ekrandan metin kopyala", "ocr yazı tanı görüntü text"),
        new("shot:region", "Ekran görüntüsü: bölge seç", ShotKeywords, "PrintScreen"),
        new("shot:window", "Ekran görüntüsü: etkin pencere", ShotKeywords, "Alt+PrintScreen"),
        new("shot:screen", "Ekran görüntüsü: tam ekran", ShotKeywords, "Ctrl+PrintScreen"),
        new("shot:last", "Ekran görüntüsü: son bölge", ShotKeywords, "Shift+PrintScreen"),
        new("shot:all", "Ekran görüntüsü: bütün ekranlar", ShotKeywords),
        new("tools:shots", "Ekran görüntüsü ayarları", ShotKeywords),
        new("agenda", "Takvim: randevular", "toplantı outlook calendar meeting"),
        new("world", "Dünya saatleri", "şehir saat dilimi clock"),
        new("rates", "Döviz ve altın", "kur dolar euro sterlin gold"),
        new("ip:copy", "IP adresimi kopyala", "adres pano address"),
        new("settings:export", "Ayarları yedekle…", "kaydet dışa aktar export backup", Bindable: false),
        new("settings:import", "Ayarları yedekten geri yükle…", "içe aktar taşı import restore", Bindable: false),
        new("update", "Güncellemeyi denetle", "yeni sürüm update", Bindable: false),
        new("look", "Görünümü düzenle…", "renk yazı font tema"),
        new("hotkeys", "Kısayol tuşlarını düzenle…", "klavye hotkey shortcut", Bindable: false),
    ];

    /// <summary>Paletin varsayılan kısayolu başka bir programdaysa sırayla denenenler. Harf ve rakam yoktur: Ctrl+Alt, AltGr'dir.</summary>
    public static IReadOnlyList<string> PaletteAlternatives { get; } = ["Ctrl+Alt+Shift+Space", "Ctrl+Alt+Home", "Ctrl+Alt+F10", "Ctrl+Shift+F10"];

    /// <summary>PrintScreen başka programdayken bölge seçmek için denenenler.</summary>
    public static IReadOnlyList<string> ShotAlternatives { get; } = ["Ctrl+Shift+PrintScreen", "Ctrl+Alt+PrintScreen", "Ctrl+Shift+F12"];

    public static AppAction? Find(string id) => All.FirstOrDefault(a => a.Id == id);
}
