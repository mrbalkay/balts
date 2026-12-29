using YuzerAda.Core.Display;

namespace YuzerAda.Core.Domain;

public enum AdState { Normal, Locked, Disabled, Expired, PasswordExpired }

/// <param name="Path">Hesabın LDAP yolu; değişiklik buna yapılır.</param>
/// <param name="PasswordSet">Parolanın son değiştiği an; ilk oturumda değiştirilecekse null.</param>
public sealed record AdUser(string Path, string Account, string Name, AdState State, string Title = "", string Department = "",
    string Mail = "", string Phone = "", DateTimeOffset? PasswordSet = null, DateTimeOffset? PasswordExpires = null, DateTimeOffset? LastSignIn = null,
    bool NeverExpires = false)
{
    private const int Disabled = 0x2;
    private const int Lockout = 0x10;
    private const int Expired = 0x800000;

    /// <param name="flags">userAccountControl ile msDS-User-Account-Control-Computed birlikte.</param>
    /// <param name="expires">accountExpires.</param>
    public static AdState StateOf(int flags, long expires, DateTimeOffset now) =>
        (flags & Lockout) != 0 ? AdState.Locked
        : (flags & Disabled) != 0 ? AdState.Disabled
        : Date(expires) <= now ? AdState.Expired
        : (flags & Expired) != 0 ? AdState.PasswordExpired
        : AdState.Normal;

    public static bool PasswordNeverExpires(int flags) => (flags & 0x10000) != 0;

    /// <summary>Windows zamanı; 0 ve en büyük değer "yok" ya da "hiçbir zaman" demektir.</summary>
    public static DateTimeOffset? Date(long time)
    {
        if (time <= 0 || time == long.MaxValue) return null;
        try { return DateTimeOffset.FromFileTime(time); }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}

public static class AdText
{
    public static string State(AdState state) => state switch
    {
        AdState.Locked => "Kilitli",
        AdState.Disabled => "Devre dışı",
        AdState.Expired => "Hesap süresi dolmuş",
        AdState.PasswordExpired => "Parolası dolmuş",
        _ => "Etkin",
    };

    /// <summary>Hesabın ayrıntı satırları.</summary>
    public static IEnumerable<string> Details(AdUser user)
    {
        string[] job = [.. new[] { user.Title, user.Department }.Where(t => t.Length > 0)];
        if (job.Length > 0) yield return string.Join(" · ", job);
        string[] contact = [.. new[] { user.Mail, user.Phone }.Where(t => t.Length > 0)];
        if (contact.Length > 0) yield return string.Join(" · ", contact);
        yield return user.PasswordSet is { } set
            ? $"Parola: {Day(set)} değişti" + (user.NeverExpires ? ", süresi dolmaz" : user.PasswordExpires is { } until ? $", {Day(until)} doluyor" : "")
            : user.NeverExpires ? "Parola: süresi dolmaz"
            : "Parola: ilk oturumda değiştirilecek";
        if (user.LastSignIn is { } last) yield return $"Son oturum: {Day(last)} (iki haftaya kadar gecikmeli)";
    }

    private static string Day(DateTimeOffset date) => date.LocalDateTime.ToString("d MMMM yyyy", Format.Turkish);

    /// <summary>Windows'un hata kodunu yapılacak işe çevirir.</summary>
    public static string Error(int code, string message) => unchecked((uint)code) switch
    {
        0x80070005 or 0x80072098 => "Bu hesapta değişiklik yapmaya yetkin yok.",
        0x80072035 or 0x800708C5 or 0x8007202F => "Parola kabul edilmedi: etki alanının parola ilkesine (uzunluk, karmaşıklık, eski parolalar) uymuyor.",
        0x8007203A or 0x800706BA or 0x80072ee7 => "Etki alanı sunucusuna ulaşılamadı. Şirket ağına ya da VPN'e bağlı mısın?",
        0x8007054B => "Etki alanına ulaşılamadı. Şirket ağına ya da VPN'e bağlı mısın? Bilgisayar bir etki alanında değilse bu araç çalışmaz.",
        0x80072020 or 0x80005000 => "Bu bilgisayar bir etki alanına bağlı görünmüyor.",
        0x80072030 => "Hesap bulunamadı; silinmiş ya da taşınmış olabilir. Yeniden ara.",
        0x8007052E => "Etki alanı oturumunu kabul etmedi. Windows'ta oturumu kapatıp açmayı dene.",
        _ => "Yapılamadı: " + message.Trim(),
    };
}
