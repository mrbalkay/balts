namespace YuzerAda.Core.Commands;

/// <summary>
/// Yalnızca adı yazılmış programı ("cmd.exe") güvenilen klasörlerde bulur. Windows kabuğu önce geçerli klasöre bakar;
/// oraya konmuş aynı adlı bir dosya, üstelik yönetici onayıyla, onun yerine çalışabilirdi.
/// </summary>
public static class CommandPath
{
    private static readonly string[] Extensions = [".exe", ".com", ".bat", ".cmd"];

    /// <summary>Tam yol; klasör veya adres içeren ya da bulunamayan hedefte null.</summary>
    public static string? Find(string target, IEnumerable<string> folders, Func<string, bool> exists)
    {
        if (target.Length == 0 || target.IndexOfAny(['\\', '/', ':']) >= 0) return null;
        string[] names = target.Contains('.') ? [target] : [.. Extensions.Select(e => target + e)];
        return folders
            .SelectMany(_ => names, (folder, name) => folder.TrimEnd('\\') + '\\' + name)
            .FirstOrDefault(exists);
    }
}
