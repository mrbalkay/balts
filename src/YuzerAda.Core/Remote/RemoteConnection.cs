using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Remote;

public enum RemoteKind { Rdp, Ssh }

/// <summary>Kayıtlı uzak bağlantı. Parola tutulmaz: RDP'de Windows, SSH'de anahtar ya da ssh'nin kendi sorusu kullanılır.</summary>
public sealed class RemoteConnection
{
    public string Name { get; set; } = "";
    public RemoteKind Kind { get; set; }
    public string Host { get; set; } = "";

    /// <summary>0: türün varsayılan kapısı.</summary>
    public int Port { get; set; }

    /// <summary>Yalnızca SSH'de; boşsa Windows'taki kullanıcı adı.</summary>
    public string User { get; set; } = "";
}

/// <summary>Bağlantı listesi ve bağlanan komutlar.</summary>
public static class RemoteConnections
{
    public const int Limit = 60;

    public static string Id(RemoteConnection c) => $"remote:{(c.Kind == RemoteKind.Rdp ? "rdp" : "ssh")}:{Address(c).ToLowerInvariant()}";

    /// <summary>"ali@sunucu:2222"; varsayılan kapı yazılmaz.</summary>
    public static string Address(RemoteConnection c) =>
        (c.User.Length > 0 ? c.User + "@" : "") + (c.Port == 0 ? c.Host : $"{Bracketed(c.Host)}:{c.Port}");

    /// <summary>"Ad = [kullanıcı@]sunucu[:kapı]". Olmazsa null döner ve nedenini yazar.</summary>
    public static RemoteConnection? Read(string? input, RemoteKind kind, out string error)
    {
        var text = (input ?? "").Trim();
        var split = text.LastIndexOf('=');
        var name = split < 0 ? "" : text[..split].Trim();
        var address = text[(split + 1)..].Trim();
        var at = address.LastIndexOf('@');
        var user = at < 0 ? "" : address[..at];
        error = "Anlaşılamadı. Örnek: " + (kind == RemoteKind.Rdp ? "Dosya sunucusu = 10.0.0.5" : "Web = root@10.0.0.8:22");
        if (name.Any(char.IsControl) || (at >= 0 && !IsUser(user))) return null;
        if (!EndpointParser.TryParse(address[(at + 1)..], out var endpoint) || endpoint.Kind == ProbeKind.Http || endpoint.Host.Contains('%')) return null;
        if (kind == RemoteKind.Rdp && user.Length > 0)
        {
            error = "Uzak masaüstünde kullanıcı adını bağlanırken Windows sorar ve hatırlar; yalnızca sunucuyu yaz.";
            return null;
        }
        error = "";
        var port = endpoint.Port == DefaultPort(kind) ? 0 : endpoint.Port;
        var connection = new RemoteConnection { Kind = kind, Host = endpoint.Host, Port = port, User = user };
        connection.Name = name.Length > 0 ? name : Address(connection);
        return connection;
    }

    public static bool TryAdd(List<RemoteConnection> list, RemoteConnection connection, out string error)
    {
        error = list.Any(c => Id(c) == Id(connection)) ? "Bu bağlantı zaten listede."
            : list.Count >= Limit ? $"En çok {Limit} bağlantı eklenebilir."
            : "";
        if (error.Length > 0) return false;
        list.Add(connection);
        return true;
    }

    /// <summary>Bağlantıyı açan komut. Bütün parçalar Read'in kurallarından geçmiştir; komut satırında özel anlamı olan karakter taşıyamaz.</summary>
    public static QuickCommand Command(RemoteConnection c) => c.Kind == RemoteKind.Rdp
        ? new QuickCommand { Name = c.Name, Target = "mstsc.exe", Arguments = $"/v:{(c.Port == 0 ? c.Host : $"{Bracketed(c.Host)}:{c.Port}")}" }
        // cmd /k: bağlanamazsa pencere kapanmaz, nedeni okunur.
        : new QuickCommand { Name = c.Name, Target = "cmd.exe", Arguments = $"/k ssh {(c.Port == 0 ? "" : $"-p {c.Port} ")}{(c.User.Length > 0 ? c.User + "@" : "")}{c.Host}" };

    /// <summary>İzlenen sunucuya listeye eklemeden bağlanmak için; adres web sitesi de olabilir.</summary>
    public static RemoteConnection? FromMonitor(string address, RemoteKind kind) =>
        EndpointParser.TryParse(address, out var endpoint) && !endpoint.Host.Contains('%')
            ? new RemoteConnection { Name = endpoint.Host, Kind = kind, Host = endpoint.Host }
            : null;

    public static List<RemoteConnection> Clean(List<RemoteConnection>? list) =>
        [.. (list ?? []).Where(c => c is { Host: not null } && Enum.IsDefined(c.Kind))
            .Select(c =>
            {
                var clean = Read((string.IsNullOrEmpty(c.User) ? "" : c.User + "@") + (c.Port == 0 ? c.Host : $"{Bracketed(c.Host)}:{c.Port}"), c.Kind, out _);
                if (clean is not null && !string.IsNullOrWhiteSpace(c.Name)) clean.Name = c.Name.Trim();
                return clean;
            }).OfType<RemoteConnection>().DistinctBy(Id).Take(Limit)];

    private static int DefaultPort(RemoteKind kind) => kind == RemoteKind.Rdp ? 3389 : 22;

    private static string Bracketed(string host) => host.Contains(':') ? $"[{host}]" : host;

    /// <summary>'-' ile başlayan ad ssh'ye seçenek gibi görünürdü.</summary>
    private static bool IsUser(string user) =>
        user.Length is > 0 and <= 64 && user[0] != '-' && user.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or '\\') && user[^1] != '\\';
}
