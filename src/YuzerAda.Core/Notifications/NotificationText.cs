using YuzerAda.Core.Island;

namespace YuzerAda.Core.Notifications;

public static class NotificationText
{
    /// <summary>İlk dolu satır gönderendir. Hiç yazı yoksa null.</summary>
    public static IslandMessage? ToMessage(string app, IReadOnlyList<string> lines, bool senderOnly)
    {
        var clean = lines
            .Select(l => string.Join(' ', l.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Where(l => l.Length > 0)
            .ToList();
        if (clean.Count == 0) return null;
        return new IslandMessage(app, clean[0], senderOnly ? "Yeni bildirim" : string.Join(' ', clean.Skip(1)));
    }
}
