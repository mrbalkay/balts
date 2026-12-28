using System.Globalization;

namespace YuzerAda.Core.Hotkeys;

/// <summary>Windows sanal tuş kodları ile saklanan (İngilizce) tuş adları arasındaki eşleme.</summary>
internal static class KeyNames
{
    /// <summary>Yazılış sırasıyla değiştirici tuşlar; Windows'un kendi yazımı gibi ("Win+Shift+S") Win başta.</summary>
    public static readonly (HotkeyModifiers Flag, string Name)[] Modifiers =
        [(HotkeyModifiers.Win, "Win"), (HotkeyModifiers.Control, "Ctrl"), (HotkeyModifiers.Alt, "Alt"), (HotkeyModifiers.Shift, "Shift")];

    public const HotkeyModifiers AllModifiers =
        HotkeyModifiers.Win | HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift;

    private static readonly Dictionary<string, HotkeyModifiers> ModifierByName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = HotkeyModifiers.Control, ["Control"] = HotkeyModifiers.Control, ["Alt"] = HotkeyModifiers.Alt,
        ["Shift"] = HotkeyModifiers.Shift, ["Win"] = HotkeyModifiers.Win, ["Windows"] = HotkeyModifiers.Win,
    };

    private static readonly Dictionary<int, string> ByCode = Build();

    private static readonly Dictionary<string, int> ByName =
        new(ByCode.Select(p => KeyValuePair.Create(p.Value, p.Key)), StringComparer.OrdinalIgnoreCase)
        {
            ["Boşluk"] = 0x20, ["Sekme"] = 0x09, ["Sil"] = 0x2E,
        };

    private static Dictionary<int, string> Build()
    {
        Dictionary<int, string> names = new()
        {
            [0x08] = "Backspace", [0x09] = "Tab", [0x0D] = "Enter", [0x13] = "Pause", [0x1B] = "Esc", [0x20] = "Space",
            [0x21] = "PageUp", [0x22] = "PageDown", [0x23] = "End", [0x24] = "Home",
            [0x25] = "Left", [0x26] = "Up", [0x27] = "Right", [0x28] = "Down",
            [0x2C] = "PrintScreen", [0x2D] = "Insert", [0x2E] = "Delete",
        };
        for (var c = '0'; c <= '9'; c++) names[c] = c.ToString();
        for (var c = 'A'; c <= 'Z'; c++) names[c] = c.ToString();
        for (var i = 0; i <= 9; i++) names[0x60 + i] = $"Num{i}";
        for (var i = 1; i <= 24; i++) names[0x6F + i] = $"F{i}";
        return names;
    }

    /// <summary>Saklanan ad; adı olmayan (klavye düzenine bağlı) tuşlar "VK186" gibi yazılır.</summary>
    public static string Canonical(int key) =>
        ByCode.TryGetValue(key, out var name) ? name : "VK" + key.ToString(CultureInfo.InvariantCulture);

    /// <summary>Kullanıcıya gösterilen ad; adı olmayan tuş için null.</summary>
    public static string? Turkish(int key) => key switch
    {
        0x08 => "Geri", 0x09 => "Sekme", 0x20 => "Boşluk", 0x21 => "Sayfa Yukarı", 0x22 => "Sayfa Aşağı",
        0x25 => "Sol", 0x26 => "Yukarı", 0x27 => "Sağ", 0x28 => "Aşağı", 0x2D => "Ekle", 0x2E => "Sil",
        >= 0x60 and <= 0x69 => $"Sayısal {(char)('0' + key - 0x60)}",
        _ => ByCode.GetValueOrDefault(key),
    };

    /// <summary>Shift, Ctrl, Alt, Win ve bunların sol/sağ kodları.</summary>
    public static bool IsModifier(int key) => key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    /// <summary>Klavye düzenine göre değişen noktalama/harf tuşları (VK_OEM_*); Türkçe klavyede Ö, Ç, Ş, İ, Ğ, Ü, "&lt;" gibi.</summary>
    public static bool IsLayoutCharacter(int key) => key is (>= 0xBA and <= 0xC0) or (>= 0xDB and <= 0xDF) or 0xE2;

    public static bool TryParseModifier(string name, out HotkeyModifiers modifier) => ModifierByName.TryGetValue(name, out modifier);

    /// <summary>"VK" kodunda yalnızca rakam olabilir; int.TryParse sondaki NUL karakterlerini görmezden geldiği için ayrıca bakılır.</summary>
    public static bool TryParseKey(string name, out int key) =>
        ByName.TryGetValue(name, out key)
        || (name.StartsWith("VK", StringComparison.OrdinalIgnoreCase)
            && !name.AsSpan(2).ContainsAnyExceptInRange('0', '9')
            && int.TryParse(name.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out key)
            && key is >= 1 and <= 254);
}
