namespace YuzerAda.Core.Settings;

public sealed class NotificationApp
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Allowed { get; set; } = true;
}

public sealed class NotificationSettings
{
    public bool Enabled { get; set; } = true;
    public bool SenderOnly { get; set; }
    public bool ShowDuringDoNotDisturb { get; set; }

    /// <summary>Outlook izinsiz de çalışır; isteyen, diğerleri için izin vermeden devam edebilsin diye bir kez sorulur.</summary>
    public bool AccessHintDismissed { get; set; }

    /// <summary>E-posta sessiz bir satırdır; Windows Rahatsız Etmeyin'i kendiliğinden açınca kaybolmasın.</summary>
    public bool MailDuringDoNotDisturb { get; set; } = true;

    /// <summary>Outlook randevusu başlamadan kaç dakika önce hatırlatılacağı; 0 kapalıdır.</summary>
    public int MeetingLead { get; set; } = 10;

    /// <summary>Şimdiye kadar bildirim gönderen uygulamalar.</summary>
    public List<NotificationApp> Apps { get; set; } = [];

    /// <summary>Uygulama ilk kez görülüyorsa ekler ve true döner.</summary>
    public bool Remember(string id, string name)
    {
        if (Apps.Any(a => a.Id == id)) return false;
        Apps.Add(new NotificationApp { Id = id, Name = name });
        return true;
    }

    public bool IsAllowed(string id) => Enabled && Apps.All(a => a.Id != id || a.Allowed);
}
