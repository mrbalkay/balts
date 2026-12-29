using System.Text;

namespace YuzerAda.Core.Domain;

/// <summary>Active Directory'de kullanıcı arayan LDAP süzgeçleri.</summary>
public static class AdQuery
{
    private const string Users = "(objectCategory=person)(objectClass=user)";

    /// <summary>Kilit süresi dolmuş olanlar da gelir; gerçekten kilitli olup olmadığı AdUser.StateOf ile anlaşılır.</summary>
    public const string Locked = "(&" + Users + "(lockoutTime>=1))";

    /// <summary>Ad, soyad, oturum açma adı ya da e-posta; başını yazmak yeter.</summary>
    public static string Find(string text)
    {
        text = text.Trim();
        // "ETKİALANI\kullanıcı" yazıldıysa yalnızca kullanıcı aranır.
        if (text.IndexOf('\\') is > 0 and var slash && !text.Contains(' ') && slash < text.Length - 1 && !text.AsSpan(slash).ContainsAny("()*\0")) text = text[(slash + 1)..];
        var safe = Escape(text);
        return text.Contains('@') ? $"(&{Users}(|(anr={safe})(userPrincipalName={safe})(mail={safe})))" : $"(&{Users}(anr={safe}))";
    }

    private static string Escape(string text)
    {
        var result = new StringBuilder();
        foreach (var c in text)
        {
            if (c is '\\' or '*' or '(' or ')' or '\0') result.Append('\\').Append(((int)c).ToString("x2"));
            else result.Append(c);
        }
        return result.ToString();
    }
}
