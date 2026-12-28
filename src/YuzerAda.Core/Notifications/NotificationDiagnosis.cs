using YuzerAda.Core.Mail;

namespace YuzerAda.Core.Notifications;

public static class NotificationDiagnosis
{
    /// <summary>Outlook'un bağlantı durumu; Outlook açık değilse boş.</summary>
    public static string ExplainOutlook(OutlookState state) => state switch
    {
        OutlookState.Connected => "Outlook'a doğrudan bağlı: Gelen Kutusu'na düşen e-posta adada görünür.",
        OutlookState.Failed => "Outlook açık ama bağlanılamadı. Outlook ile Yüzer Ada'yı kapat, ikisini de yönetici olmadan aç.",
        OutlookState.NewOutlook => "Yeni Outlook açık: yalnızca Windows bildirimi gönderirse görünür. Outlook → Ayarlar → Bildirimler'i aç.",
        _ => "",
    };

    /// <summary>Deneme bildiriminin sonucunu, ilk engelden başlayarak düz cümleyle anlatır.</summary>
    public static string Explain(bool hasAccess, bool windowsNotificationsOn, bool received, bool doNotDisturb, bool ignoreDoNotDisturb)
    {
        if (!hasAccess)
            return "Bildirim izni kapalı. “İzin ver”e bas ve açılan sayfada bildirim erişimini aç.";
        if (!windowsNotificationsOn)
            return "Windows bildirimleri kapalı. Ayarlar → Sistem → Bildirimler'i aç.";
        if (!received)
            return "Deneme bildirimi adaya ulaşmadı. Bilgisayarı yeniden başlatıp bir daha dene.";
        if (doNotDisturb && !ignoreDoNotDisturb)
            return "Bağlantı çalışıyor, ama Rahatsız Etmeyin açık. Kapat veya tepsi menüsünden o sırada da göster.";
        return "Ada çalışıyor. E-posta gelmiyorsa e-posta programının Windows bildirimleri kapalıdır; programın ayarından aç.";
    }
}
