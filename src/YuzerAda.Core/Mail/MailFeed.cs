namespace YuzerAda.Core.Mail;

/// <param name="Store">Outlook'ta postayı açmak için gereken hesap kimliği.</param>
public sealed record InboxMail(string Id, string Sender, string Subject, DateTime ReceivedAt, bool IsUnread, string Store = "");

/// <summary>Gelen kutusunun üst satırlarından yeni gelenleri ayırır. Her hesabın ilk okuması başlangıç sayılır.</summary>
public sealed class MailFeed
{
    private readonly Dictionary<string, (DateTime Since, HashSet<string> Seen)> _stores = [];

    public IReadOnlyList<InboxMail> TakeNew(string store, IReadOnlyList<InboxMail> newest)
    {
        if (!_stores.TryGetValue(store, out var known))
        {
            var since = newest.Count == 0 ? DateTime.MinValue : newest.Max(m => m.ReceivedAt);
            _stores[store] = (since, [.. newest.Select(m => m.Id)]);
            return [];
        }
        // Listeye sonradan giren eski posta (üsttekiler silinince) yeni değildir.
        return [.. newest.Where(m => m.ReceivedAt >= known.Since && known.Seen.Add(m.Id) && m.IsUnread).OrderBy(m => m.ReceivedAt)];
    }
}
