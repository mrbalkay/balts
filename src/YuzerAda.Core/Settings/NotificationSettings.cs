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

    /// <summary>İzin gerektiği kullanıcıya bir kez söylenir.</summary>
    public bool AccessHintShown { get; set; }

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
