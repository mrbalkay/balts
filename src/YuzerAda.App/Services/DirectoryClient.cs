using System.DirectoryServices;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using YuzerAda.Core.Domain;

namespace YuzerAda.App.Services;

/// <summary>
/// Active Directory kullanıcılarını arar, kilidini açar, parolasını değiştirir. Oturum açmış kullanıcının yetkisi kullanılır;
/// kullanıcı adı ve parola sorulmaz. Trafik imzalı ve şifrelidir. Yöntemler ağı bekler; UI dışında çağrılmalıdır.
/// </summary>
public sealed class DirectoryClient(string server)
{
    public const int Limit = 25;
    private const AuthenticationTypes Safe = AuthenticationTypes.Secure | AuthenticationTypes.Signing | AuthenticationTypes.Sealing;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

    private static readonly string[] Fields =
    [
        "sAMAccountName", "userPrincipalName", "displayName", "cn", "title", "department", "mail", "telephoneNumber", "userAccountControl",
        "msDS-User-Account-Control-Computed", "accountExpires", "pwdLastSet", "msDS-UserPasswordExpiryTimeComputed", "lastLogonTimestamp",
    ];

    /// <summary>Hatayı kullanıcıya söylenecek metne çevirir; tanınmayan hata olduğu gibi geçer.</summary>
    public static string Explain(Exception e)
    {
        if (e is TargetInvocationException { InnerException: { } inner }) e = inner;
        return AdText.Error(e is DirectoryServicesCOMException or COMException or UnauthorizedAccessException ? e.HResult : 0, e.Message);
    }

    public List<AdUser> Find(string text) => Search(AdQuery.Find(text), Limit, 0);

    /// <summary>Kilit süresi dolanların kaydı durur ve burada ayıklanır; bu yüzden hepsi sayfa sayfa okunur.</summary>
    public List<AdUser> FindLocked() => [.. Search(AdQuery.Locked, 0, 500).Where(u => u.State == AdState.Locked)];

    public void Unlock(AdUser user)
    {
        using var entry = Open(user.Path);
        entry.Properties["lockoutTime"].Value = 0;
        entry.CommitChanges();
    }

    /// <summary>Parola tek başına yazılır; sonraki adım olmazsa hata, parolanın değişmiş olduğunu söyler.</summary>
    public void SetPassword(AdUser user, string password, bool mustChange, bool unlock)
    {
        using var entry = Open(user.Path);
        entry.Properties["unicodePwd"].Value = Encoding.Unicode.GetBytes($"\"{password}\"");
        entry.CommitChanges();
        if (!mustChange && !unlock) return;
        try
        {
            if (mustChange) entry.Properties["pwdLastSet"].Value = 0;
            if (unlock) entry.Properties["lockoutTime"].Value = 0;
            entry.CommitChanges();
        }
        catch (Exception e)
        {
            throw new PasswordHalfDoneException(e);
        }
    }

    private DirectoryEntry Open(string path) => new(path, null, null, Safe);

    private List<AdUser> Search(string filter, int limit, int page)
    {
        var prefix = server.Length > 0 ? $"LDAP://{server}/" : "LDAP://";
        using var rootInfo = Open(prefix + "RootDSE");
        var domain = (string)(rootInfo.Properties["defaultNamingContext"].Value ?? throw new InvalidOperationException("etki alanı adı okunamadı"));
        using var root = Open(prefix + domain);
        using var search = new DirectorySearcher(root, filter, Fields)
        {
            SizeLimit = limit, PageSize = page, ClientTimeout = Patience, ServerTimeLimit = Patience, ReferralChasing = ReferralChasingOption.None,
        };
        using var results = search.FindAll();
        var now = DateTimeOffset.Now;
        var users = new List<AdUser>();
        foreach (SearchResult r in results)
        {
            var account = Text(r, "sAMAccountName") is { Length: > 0 } sam ? sam : Text(r, "userPrincipalName");
            var name = Text(r, "displayName") is { Length: > 0 } shown ? shown : Text(r, "cn");
            var flags = (int)(Number(r, "userAccountControl") | Number(r, "msDS-User-Account-Control-Computed"));
            users.Add(new AdUser(r.Path, account, name, AdUser.StateOf(flags, Number(r, "accountExpires"), now), Text(r, "title"), Text(r, "department"),
                Text(r, "mail"), Text(r, "telephoneNumber"), AdUser.Date(Number(r, "pwdLastSet")), AdUser.Date(Number(r, "msDS-UserPasswordExpiryTimeComputed")),
                AdUser.Date(Number(r, "lastLogonTimestamp")), AdUser.PasswordNeverExpires(flags)));
        }
        return [.. users.OrderBy(u => u.Name, StringComparer.Create(Core.Display.Format.Turkish, true))];
    }

    private static string Text(SearchResult r, string field) => r.Properties[field] is { Count: > 0 } values ? values[0]?.ToString() ?? "" : "";

    private static long Number(SearchResult r, string field) =>
        r.Properties[field] is { Count: > 0 } values && values[0] is IConvertible value ? Convert.ToInt64(value) : 0;
}

/// <summary>Parola değişti ama ardından istenen (ilk oturumda değiştirme, kilit açma) yapılamadı.</summary>
public sealed class PasswordHalfDoneException(Exception inner) : Exception("Parola değişti, ama ek ayarlar yapılamadı. " + DirectoryClient.Explain(inner), inner);
