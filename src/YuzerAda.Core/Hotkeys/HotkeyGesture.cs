using System.Globalization;

namespace YuzerAda.Core.Hotkeys;

/// <summary>Değerler Win32 MOD_* bayraklarıyla aynıdır; değiştirilmemeli.</summary>
[Flags]
public enum HotkeyModifiers { None = 0, Alt = 1, Control = 2, Shift = 4, Win = 8 }

/// <summary>Genel kısayol: değiştirici tuşlar ve bir Windows sanal tuş kodu.</summary>
public readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, int Key)
{
    private const int PrintScreen = 0x2C;

    /// <summary>Windows'un kendine ayırdığı ya da kullanıcıyı kilitleyecek birleşimler.</summary>
    private static readonly HashSet<HotkeyGesture> Reserved =
    [
        .. new[]
        {
            "Ctrl+Alt+Delete", "Alt+Tab", "Alt+Shift+Tab", "Alt+F4", "Ctrl+Shift+Esc", "Ctrl+Esc", "Alt+Esc", "Alt+Space",
            "Win+L", "Win+D", "Win+E", "Win+R", "Win+Tab",
        }.Select(text => TryParse(text, out var gesture) ? gesture : throw new FormatException(text)),
    ];

    /// <summary>Saklanan biçimi okur; büyük-küçük harf ve değiştirici sırası önemsizdir, tek tuş sonda olmalıdır.</summary>
    public static bool TryParse(string? text, out HotkeyGesture gesture)
    {
        gesture = default;
        if (text is null) return false;
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = HotkeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            if (!KeyNames.TryParseModifier(part, out var modifier) || modifiers.HasFlag(modifier)) return false;
            modifiers |= modifier;
        }
        if (!KeyNames.TryParseKey(parts[^1], out var key)) return false;
        gesture = new(modifiers, key);
        return true;
    }

    /// <summary>Ayarlarda saklanan biçim: "Ctrl+Alt+Space".</summary>
    public override string ToString() => Join(KeyNames.Canonical(Key));

    /// <summary>
    /// Kullanıcının gördüğü yazı: "Ctrl+Alt+Boşluk". Adı olmayan tuşlar için klavyede basılı karakter
    /// <paramref name="keyName"/> ile sorulur; yanıt yoksa "Tuş 186" yazılır.
    /// </summary>
    public string Display(Func<int, string?>? keyName = null) => Join(
        KeyNames.Turkish(Key)
        ?? (keyName?.Invoke(Key) is { } name && !string.IsNullOrWhiteSpace(name) ? name : $"Tuş {Key.ToString(CultureInfo.InvariantCulture)}"));

    /// <summary>Genel kısayol olarak kaydedilebilir mi? Tek başına ya da yalnızca Shift ile basılan tuşlar yazmayı bozar; F13-F24 ve PrintScreen yazı yazmaz.</summary>
    public bool IsValid =>
        Key is >= 1 and <= 254 && !KeyNames.IsModifier(Key) && (Modifiers & ~KeyNames.AllModifiers) == 0
        && ((Modifiers & ~HotkeyModifiers.Shift) != 0 || Key is >= 0x7C and <= 0x87 or PrintScreen)
        && !Reserved.Contains(this);

    /// <summary>Kaydedilebilir ama sorun çıkarabilecek birleşim için uyarı; yoksa null.</summary>
    public string? Warning
    {
        get
        {
            if (!IsValid) return null;
            bool letter = Key is >= 'A' and <= 'Z', digit = Key is >= '0' and <= '9';
            return (Modifiers & ~HotkeyModifiers.Shift, Shift: Modifiers.HasFlag(HotkeyModifiers.Shift)) switch
            {
                (HotkeyModifiers.Control | HotkeyModifiers.Alt, false) when letter || digit || KeyNames.IsLayoutCharacter(Key) =>
                    "Bu birleşim AltGr ile aynıdır; @, €, # gibi karakterlerin yazılmasını engelleyebilir.",
                (HotkeyModifiers.Win, _) when letter || digit => "Windows'un kendi kısayollarıyla çakışabilir.",
                (HotkeyModifiers.Control, _) when letter => "Birçok programın kendi kısayoluyla çakışabilir (kopyala, yapıştır, kaydet…).",
                _ => null,
            };
        }
    }

    private string Join(string key)
    {
        var modifiers = Modifiers;
        return string.Join('+', [.. KeyNames.Modifiers.Where(m => modifiers.HasFlag(m.Flag)).Select(m => m.Name), key]);
    }
}
