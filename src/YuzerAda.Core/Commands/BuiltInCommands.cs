using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Commands;

/// <summary>Windows yöneticisinin sık açtığı araçlar; kullanıcının eklediklerinden önce listelenir.</summary>
public static class BuiltInCommands
{
    public static IReadOnlyList<QuickCommand> All { get; } =
    [
        Command("Uzak Masaüstü", "mstsc.exe"),
        Command("Hizmetler", "services.msc"),
        Command("Olay Görüntüleyicisi", "eventvwr.msc"),
        Command("Aygıt Yöneticisi", "devmgmt.msc"),
        Command("Görev Yöneticisi", "taskmgr.exe"),
        Command("Bilgisayar Yönetimi", "compmgmt.msc"),
        Command("Disk Yönetimi", "diskmgmt.msc"),
        Command("Ağ Bağlantıları", "ncpa.cpl"),
        Command("Güvenlik Duvarı", "wf.msc"),
        Command("Görev Zamanlayıcı", "taskschd.msc"),
        Command("Kaynak İzleyicisi", "resmon.exe"),
        Command("Sistem Bilgisi", "msinfo32.exe"),
        Command("Programlar ve Özellikler", "appwiz.cpl"),
        Command("Yerel Kullanıcılar ve Gruplar", "lusrmgr.msc"),
        Command("Grup İlkesi Düzenleyicisi", "gpedit.msc"),
        Command("Kayıt Defteri Düzenleyicisi", "regedit.exe"),
        Command("Ortam Değişkenleri", "rundll32.exe", "sysdm.cpl,EditEnvironmentVariables"),
        Command("Denetim Masası", "control.exe"),
        Command("PowerShell (yönetici)", "powershell.exe", admin: true),
        Command("Komut İstemi (yönetici)", "cmd.exe", admin: true),
        Command("hosts dosyası (yönetici)", "notepad.exe", @"%SystemRoot%\System32\drivers\etc\hosts", admin: true),
        Command("DNS önbelleğini temizle", "ipconfig.exe", "/flushdns"),
    ];

    private static QuickCommand Command(string name, string target, string arguments = "", bool admin = false) =>
        new() { Name = name, Target = target, Arguments = arguments, Admin = admin };
}
