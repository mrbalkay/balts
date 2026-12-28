namespace YuzerAda.Core.Mail;

public enum OutlookState { NotRunning, Connected, NewOutlook, Failed }

public static class MailRules
{
    private static readonly string[] Names = ["mail", "outlook", "posta", "thunderbird"];

    public static bool IsMail(string app) => Names.Any(n => app.Contains(n, StringComparison.OrdinalIgnoreCase));

    /// <summary>Aynı e-posta hem Outlook'tan hem Windows bildiriminden gelirse iki kez gösterilmesin.</summary>
    public static bool IsSame(IEnumerable<string> toastLines, string subject)
    {
        var wanted = Clean(subject);
        return wanted.Length > 0 && toastLines.Any(l => Clean(l).StartsWith(wanted, StringComparison.OrdinalIgnoreCase));
    }

    private static string Clean(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
