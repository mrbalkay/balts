using System.Globalization;
using YuzerAda.Core.Hotkeys;
using static YuzerAda.Core.Hotkeys.HotkeyModifiers;

namespace YuzerAda.Core.Tests;

public class HotkeyGestureTests
{
    private static HotkeyGesture Parse(string text)
    {
        Assert.True(HotkeyGesture.TryParse(text, out var gesture), text);
        return gesture;
    }

    [Fact]
    public void Modifiers_MatchWin32Flags() =>
        Assert.Equal((0, 1, 2, 4, 8), ((int)None, (int)Alt, (int)Control, (int)Shift, (int)Win));

    [Theory]
    [InlineData(Control | Alt, 0x20, "Ctrl+Alt+Space")]
    [InlineData(Shift | Control, 0x74, "Ctrl+Shift+F5")]
    [InlineData(Win | Shift, 0x4B, "Win+Shift+K")]
    [InlineData(Win | Control, 0x4B, "Win+Ctrl+K")]
    [InlineData(Win | Shift | Alt | Control, 0x41, "Win+Ctrl+Alt+Shift+A")]
    [InlineData(None, 0x87, "F24")]
    [InlineData(Control, 0x30, "Ctrl+0")]
    [InlineData(Control, 0x39, "Ctrl+9")]
    [InlineData(Control, 0x5A, "Ctrl+Z")]
    [InlineData(Control, 0x70, "Ctrl+F1")]
    [InlineData(Control, 0x09, "Ctrl+Tab")]
    [InlineData(Control, 0x0D, "Ctrl+Enter")]
    [InlineData(Control, 0x08, "Ctrl+Backspace")]
    [InlineData(Control, 0x1B, "Ctrl+Esc")]
    [InlineData(Control, 0x2D, "Ctrl+Insert")]
    [InlineData(Control, 0x2E, "Ctrl+Delete")]
    [InlineData(Control, 0x24, "Ctrl+Home")]
    [InlineData(Control, 0x23, "Ctrl+End")]
    [InlineData(Control, 0x21, "Ctrl+PageUp")]
    [InlineData(Control, 0x22, "Ctrl+PageDown")]
    [InlineData(Control, 0x25, "Ctrl+Left")]
    [InlineData(Control, 0x26, "Ctrl+Up")]
    [InlineData(Control, 0x27, "Ctrl+Right")]
    [InlineData(Control, 0x28, "Ctrl+Down")]
    [InlineData(Control, 0x60, "Ctrl+Num0")]
    [InlineData(Control, 0x69, "Ctrl+Num9")]
    [InlineData(Control, 0x13, "Ctrl+Pause")]
    [InlineData(Control, 0x2C, "Ctrl+PrintScreen")]
    [InlineData(Control | Alt, 186, "Ctrl+Alt+VK186")]
    [InlineData(Control, 0x6B, "Ctrl+VK107")]
    public void ToString_IsCanonical(HotkeyModifiers modifiers, int key, string expected) =>
        Assert.Equal(expected, new HotkeyGesture(modifiers, key).ToString());

    [Theory]
    [InlineData("Ctrl+Alt+Space", Control | Alt, 0x20)]
    [InlineData("ctrl+shift+i", Control | Shift, 0x49)]
    [InlineData("CTRL+SHIFT+I", Control | Shift, 0x49)]
    [InlineData("  Ctrl +  Alt+ f5 ", Control | Alt, 0x74)]
    [InlineData("Control+Windows+K", Control | Win, 0x4B)]
    [InlineData("win+shift+k", Win | Shift, 0x4B)]
    [InlineData("Shift+Win+Alt+Ctrl+A", Control | Alt | Shift | Win, 0x41)]
    [InlineData("F13", None, 0x7C)]
    [InlineData("A", None, 0x41)]
    [InlineData("Ctrl+7", Control, 0x37)]
    [InlineData("Ctrl+num7", Control, 0x67)]
    [InlineData("Alt+pagedown", Alt, 0x22)]
    [InlineData("Ctrl+PRINTSCREEN", Control, 0x2C)]
    [InlineData("Ctrl+Alt+VK186", Control | Alt, 186)]
    [InlineData("Ctrl+Alt+vk1", Control | Alt, 1)]
    [InlineData("Ctrl+Alt+VK254", Control | Alt, 254)]
    [InlineData("Ctrl+Alt+Boşluk", Control | Alt, 0x20)]
    [InlineData("Ctrl+Alt+BOŞLUK", Control | Alt, 0x20)]
    [InlineData("Ctrl+sekme", Control, 0x09)]
    [InlineData("Ctrl+Alt+Sil", Control | Alt, 0x2E)]
    public void TryParse_ReadsGesture(string text, HotkeyModifiers modifiers, int key) =>
        Assert.Equal(new HotkeyGesture(modifiers, key), Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+Alt+")]
    [InlineData("+A")]
    [InlineData("Ctrl++A")]
    [InlineData("Ctrl+ +A")]
    [InlineData("Ctrl+Ctrl+A")]
    [InlineData("Ctrl+Control+A")]
    [InlineData("Win+Windows+A")]
    [InlineData("Ctrl+A+B")]
    [InlineData("A+Ctrl")]
    [InlineData("Ctrl+A+Shift")]
    [InlineData("Ctrl+Foo")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+F0")]
    [InlineData("Ctrl+Num10")]
    [InlineData("Ctrl+AB")]
    [InlineData("Ctrl+VK0")]
    [InlineData("Ctrl+VK255")]
    [InlineData("Ctrl+VK")]
    [InlineData("Ctrl+VK-5")]
    [InlineData("Ctrl+VK+5")]
    [InlineData("Ctrl+VK 65")]
    [InlineData("Ctrl+VK1e2")]
    [InlineData("Ctrl+VK99999999999999999999")]
    [InlineData("Ctrl-Alt-A")]
    [InlineData("Ctrl Alt A")]
    public void TryParse_RejectsEverythingElse(string? text)
    {
        Assert.False(HotkeyGesture.TryParse(text, out var gesture));
        Assert.Equal(default, gesture);
    }

    [Fact]
    public void TryParse_AndToString_RoundTripEveryKey()
    {
        for (var key = 1; key <= 254; key++)
        {
            var gesture = new HotkeyGesture(Control | Shift, key);
            Assert.Equal(gesture, Parse(gesture.ToString()));
        }
    }

    /// <summary>Türkçe Q klavyede "İ" ayrı bir tuştur (VK222); "I" tuşuyla (0x49) karıştırılmaz.</summary>
    [Theory]
    [InlineData("Ctrl+Shift+İ")]
    [InlineData("Ctrl+Shift+ı")]
    [InlineData("WİN+K")]
    public void TryParse_IsOrdinal_TurkishDottedIIsNotI(string text) => Assert.False(HotkeyGesture.TryParse(text, out _));

    [Fact]
    public void ParseAndFormat_DoNotDependOnCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            Assert.Equal(new HotkeyGesture(Control | Shift, 0x49), Parse("ctrl+shift+i"));
            Assert.Equal(new HotkeyGesture(Win, 0x49), Parse("WIN+I"));
            Assert.Equal(new HotkeyGesture(Control, 0x2D), Parse("CTRL+INSERT"));
            Assert.Equal("Ctrl+Shift+I", Parse("ctrl+shift+i").ToString());
            Assert.Equal("Ctrl+Alt+VK186", Parse("ctrl+alt+vk186").ToString());
            Assert.Equal("Ctrl+Alt+Tuş 186", Parse("ctrl+alt+vk186").Display());
            Assert.Equal("Win+Shift+I", Parse("win+shift+i").Display());
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Theory]
    [InlineData("Ctrl+Alt+Space", "Ctrl+Alt+Boşluk")]
    [InlineData("Ctrl+Tab", "Ctrl+Sekme")]
    [InlineData("Ctrl+Enter", "Ctrl+Enter")]
    [InlineData("Ctrl+Backspace", "Ctrl+Geri")]
    [InlineData("Ctrl+Alt+Delete", "Ctrl+Alt+Sil")]
    [InlineData("Ctrl+Insert", "Ctrl+Ekle")]
    [InlineData("Ctrl+PageUp", "Ctrl+Sayfa Yukarı")]
    [InlineData("Ctrl+PageDown", "Ctrl+Sayfa Aşağı")]
    [InlineData("Alt+Left", "Alt+Sol")]
    [InlineData("Alt+Right", "Alt+Sağ")]
    [InlineData("Alt+Up", "Alt+Yukarı")]
    [InlineData("Alt+Down", "Alt+Aşağı")]
    [InlineData("Ctrl+Num0", "Ctrl+Sayısal 0")]
    [InlineData("Ctrl+Num9", "Ctrl+Sayısal 9")]
    [InlineData("Shift+Win+K", "Win+Shift+K")]
    [InlineData("Shift+Alt+Ctrl+Win+7", "Win+Ctrl+Alt+Shift+7")]
    [InlineData("Ctrl+Shift+F5", "Ctrl+Shift+F5")]
    [InlineData("F13", "F13")]
    [InlineData("Ctrl+Esc", "Ctrl+Esc")]
    [InlineData("Ctrl+Home", "Ctrl+Home")]
    [InlineData("Ctrl+End", "Ctrl+End")]
    [InlineData("Ctrl+Pause", "Ctrl+Pause")]
    [InlineData("Ctrl+PrintScreen", "Ctrl+PrintScreen")]
    [InlineData("Ctrl+Alt+VK186", "Ctrl+Alt+Tuş 186")]
    public void Display_IsTurkish(string canonical, string expected) => Assert.Equal(expected, Parse(canonical).Display());

    [Fact]
    public void Display_AsksTheAppOnlyForUnnamedKeys()
    {
        var asked = new List<int>();
        string? Name(int key)
        {
            asked.Add(key);
            return key == 186 ? "Ö" : key == 191 ? "  " : key == 192 ? "" : null;
        }

        Assert.Equal("Ctrl+Alt+Ö", Parse("Ctrl+Alt+VK186").Display(Name));
        Assert.Equal("Ctrl+Alt+Tuş 191", Parse("Ctrl+Alt+VK191").Display(Name));
        Assert.Equal("Ctrl+Alt+Tuş 192", Parse("Ctrl+Alt+VK192").Display(Name));
        Assert.Equal("Ctrl+Alt+Tuş 220", Parse("Ctrl+Alt+VK220").Display(Name));
        Assert.Equal("Ctrl+Alt+Boşluk", Parse("Ctrl+Alt+Space").Display(Name));
        Assert.Equal("Ctrl+Alt+A", Parse("Ctrl+Alt+A").Display(Name));
        Assert.Equal([186, 191, 192, 220], asked);
    }

    [Theory]
    [InlineData("Ctrl+Alt+Space")]
    [InlineData("Ctrl+Shift+F5")]
    [InlineData("Win+Shift+K")]
    [InlineData("Ctrl+A")]
    [InlineData("Alt+A")]
    [InlineData("Win+F1")]
    [InlineData("Ctrl+F12")]
    [InlineData("Ctrl+Alt+VK186")]
    [InlineData("Ctrl+Alt+VK254")]
    [InlineData("Win+Ctrl+Alt+Shift+A")]
    [InlineData("F13")]
    [InlineData("F24")]
    [InlineData("Shift+F13")]
    [InlineData("Ctrl+F24")]
    [InlineData("PrintScreen")]
    [InlineData("Shift+PrintScreen")]
    [InlineData("Alt+PrintScreen")]
    public void IsValid_NeedsCtrlAltOrWin_ExceptKeysThatTypeNothing(string text) => Assert.True(Parse(text).IsValid);

    [Theory]
    [InlineData("A")]
    [InlineData("Shift+A")]
    [InlineData("Space")]
    [InlineData("F12")]
    [InlineData("Shift+F12")]
    [InlineData("Shift+VK136")]
    [InlineData("Shift+Delete")]
    public void IsValid_RejectsBareAndShiftOnlyKeys(string text) => Assert.False(Parse(text).IsValid);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(255)]
    [InlineData(0x141)]
    [InlineData(0x10)]
    [InlineData(0x11)]
    [InlineData(0x12)]
    [InlineData(0x5B)]
    [InlineData(0x5C)]
    [InlineData(0xA0)]
    [InlineData(0xA1)]
    [InlineData(0xA2)]
    [InlineData(0xA3)]
    [InlineData(0xA4)]
    [InlineData(0xA5)]
    public void IsValid_RejectsOutOfRangeAndModifierKeys(int key) => Assert.False(new HotkeyGesture(Control | Alt, key).IsValid);

    [Fact]
    public void IsValid_RejectsUnknownModifierBits()
    {
        Assert.False(new HotkeyGesture(Control | (HotkeyModifiers)16, 0x41).IsValid);
        Assert.False(new HotkeyGesture((HotkeyModifiers)0x4000, 0x7C).IsValid);
    }

    [Theory]
    [InlineData("Ctrl+Alt+Delete")]
    [InlineData("Alt+Tab")]
    [InlineData("Alt+Shift+Tab")]
    [InlineData("Alt+F4")]
    [InlineData("Ctrl+Shift+Esc")]
    [InlineData("Ctrl+Esc")]
    [InlineData("Alt+Esc")]
    [InlineData("Alt+Space")]
    [InlineData("Win+L")]
    [InlineData("Win+D")]
    [InlineData("Win+E")]
    [InlineData("Win+R")]
    [InlineData("Win+Tab")]
    public void IsValid_RejectsCombinationsReservedByWindows(string text) => Assert.False(Parse(text).IsValid);

    /// <summary>Yasak yalnızca tam eşleşmedir; aynı tuşun başka birleşimleri serbesttir.</summary>
    [Theory]
    [InlineData("Ctrl+Alt+Shift+Delete")]
    [InlineData("Ctrl+Delete")]
    [InlineData("Ctrl+Tab")]
    [InlineData("Ctrl+F4")]
    [InlineData("Ctrl+Alt+Esc")]
    [InlineData("Ctrl+Alt+Space")]
    [InlineData("Win+Shift+L")]
    [InlineData("Ctrl+Alt+L")]
    public void IsValid_AllowsNeighboursOfReservedCombinations(string text) => Assert.True(Parse(text).IsValid);

    private const string AltGrWarning = "Bu birleşim AltGr ile aynıdır; @, €, # gibi karakterlerin yazılmasını engelleyebilir.";
    private const string WindowsWarning = "Windows'un kendi kısayollarıyla çakışabilir.";
    private const string ProgramWarning = "Birçok programın kendi kısayoluyla çakışabilir (kopyala, yapıştır, kaydet…).";

    /// <summary>Türkçe klavyede AltGr = Ctrl+Alt; AltGr+Q "@" yazar.</summary>
    [Theory]
    [InlineData("Ctrl+Alt+Q", AltGrWarning)]
    [InlineData("Ctrl+Alt+3", AltGrWarning)]
    [InlineData("Ctrl+Alt+VK186", AltGrWarning)]
    [InlineData("Ctrl+Alt+VK192", AltGrWarning)]
    [InlineData("Ctrl+Alt+VK219", AltGrWarning)]
    [InlineData("Ctrl+Alt+VK223", AltGrWarning)]
    [InlineData("Ctrl+Alt+VK226", AltGrWarning)]
    [InlineData("Win+K", WindowsWarning)]
    [InlineData("Win+Shift+K", WindowsWarning)]
    [InlineData("Win+1", WindowsWarning)]
    [InlineData("Win+Shift+5", WindowsWarning)]
    [InlineData("Ctrl+C", ProgramWarning)]
    [InlineData("Ctrl+Shift+S", ProgramWarning)]
    public void Warning_NamesTheLikelyClash(string text, string expected) => Assert.Equal(expected, Parse(text).Warning);

    [Theory]
    [InlineData("Ctrl+Alt+Space")]
    [InlineData("Ctrl+Alt+F5")]
    [InlineData("Ctrl+Alt+Num1")]
    [InlineData("Ctrl+Alt+Shift+Q")]
    [InlineData("Win+Ctrl+Alt+Q")]
    [InlineData("Win+F1")]
    [InlineData("Win+Ctrl+K")]
    [InlineData("Win+Alt+K")]
    [InlineData("Win+VK186")]
    [InlineData("Ctrl+1")]
    [InlineData("Ctrl+F5")]
    [InlineData("Ctrl+Shift+F5")]
    [InlineData("Ctrl+Shift+VK186")]
    [InlineData("Alt+A")]
    [InlineData("Alt+Shift+A")]
    [InlineData("F13")]
    public void Warning_IsNullWhenNothingToWarnAbout(string text) => Assert.Null(Parse(text).Warning);

    /// <summary>AltGr yalnızca karakter tuşlarını etkiler: sayısal "+" (107), ses (175) ve Caps Lock (20) karakter yazmaz.</summary>
    [Theory]
    [InlineData("Ctrl+Alt+VK107")]
    [InlineData("Ctrl+Alt+VK175")]
    [InlineData("Ctrl+Alt+VK20")]
    public void Warning_AltGr_OnlyForCharacterKeys(string text) => Assert.Null(Parse(text).Warning);

    [Theory]
    [InlineData("Win+L")]
    [InlineData("Win+D")]
    [InlineData("Ctrl+Alt+VK16")]
    [InlineData("Shift+A")]
    [InlineData("A")]
    public void Warning_IsNullWhenInvalid(string text) => Assert.Null(Parse(text).Warning);

    // ---- Bağımsız sınama: şartnamedeki tablo ve kurallar, çözümleyiciden bağımsız kodlarla ----

    private static readonly HashSet<(int Modifiers, int Key)> ReservedByWindows =
    [
        (3, 0x2E), (1, 0x09), (5, 0x09), (1, 0x73), (6, 0x1B), (2, 0x1B), (1, 0x1B), (1, 0x20),
        (8, 0x4C), (8, 0x44), (8, 0x45), (8, 0x52), (8, 0x09),
    ];

    private static bool IsModifierKey(int key) => key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    private static bool ExpectedValid(int modifiers, int key) =>
        key is >= 1 and <= 254 && !IsModifierKey(key)
        && ((modifiers & 0b1011) != 0 || key is >= 0x7C and <= 0x87 or 0x2C)
        && !ReservedByWindows.Contains((modifiers, key));

    private static IEnumerable<HotkeyGesture> EveryGesture()
    {
        for (var modifiers = 0; modifiers <= 15; modifiers++)
            for (var key = 1; key <= 254; key++)
                yield return new((HotkeyModifiers)modifiers, key);
    }

    private static void UnderTurkishCulture(Action action)
    {
        var (culture, ui) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("tr-TR");
        try
        {
            Assert.Equal("İ", "i".ToUpper(CultureInfo.CurrentCulture)); // kültür gerçekten Türkçe harf kuralı uyguluyor mu?
            action();
        }
        finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, ui); }
    }

    [Fact]
    public void KeyCodes_FollowTheSpecTable()
    {
        for (var c = 'A'; c <= 'Z'; c++) Assert.Equal(new HotkeyGesture(Control, 0x41 + c - 'A'), Parse($"Ctrl+{c}"));
        for (var d = 0; d <= 9; d++) Assert.Equal(new HotkeyGesture(Control, 0x30 + d), Parse($"Ctrl+{d}"));
        for (var f = 1; f <= 24; f++) Assert.Equal(new HotkeyGesture(Control, 0x6F + f), Parse($"Ctrl+F{f}"));
        for (var n = 0; n <= 9; n++) Assert.Equal(new HotkeyGesture(Control, 0x60 + n), Parse($"Ctrl+Num{n}"));
        Assert.Equal(0x70, Parse("F1").Key);
        Assert.Equal(0x87, Parse("F24").Key);
    }

    [Fact]
    public void ToString_NamesEveryTableKey_AndWritesTheRestAsVkCode()
    {
        HashSet<int> named = [0x08, 0x09, 0x0D, 0x13, 0x1B, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E];
        for (var key = 0x30; key <= 0x39; key++) named.Add(key);
        for (var key = 0x41; key <= 0x5A; key++) named.Add(key);
        for (var key = 0x60; key <= 0x69; key++) named.Add(key);
        for (var key = 0x70; key <= 0x87; key++) named.Add(key);
        for (var key = 1; key <= 254; key++)
        {
            var text = new HotkeyGesture(None, key).ToString();
            if (named.Contains(key)) Assert.False(text.StartsWith("VK", StringComparison.Ordinal), text);
            else Assert.Equal("VK" + key.ToString(CultureInfo.InvariantCulture), text);
        }
    }

    [Fact]
    public void ToString_RoundTripsEveryModifierSetAndKey_AndIsStable()
    {
        foreach (var gesture in EveryGesture())
        {
            var text = gesture.ToString();
            Assert.Equal(gesture, Parse(text));
            Assert.Equal(text, Parse(text.ToUpperInvariant()).ToString());
            Assert.Equal(text, Parse(text.ToLowerInvariant()).ToString());
            Assert.Equal(text, text.Trim());
            Assert.DoesNotContain(' ', text);
        }
    }

    [Theory]
    [InlineData("+")]
    [InlineData("++")]
    [InlineData(" + ")]
    [InlineData("Ctrl+")]
    [InlineData("A+")]
    [InlineData("Ctrl+A+")]
    [InlineData("Alt+Alt+A")]
    [InlineData("Shift+shift+A")]
    [InlineData("ctrl+CTRL+A")]
    [InlineData("Win+win+A")]
    [InlineData("Alt+Ctrl+Alt+A")]
    [InlineData("Ctrl+Alt+Shift+Win")]
    [InlineData("Ctrl+A B")]
    [InlineData("Ctrl+Fn")]
    [InlineData("Ctrl+F-1")]
    [InlineData("Ctrl+F100")]
    [InlineData("Ctrl+Num")]
    [InlineData("Ctrl+Num-1")]
    [InlineData("Ctrl+00")]
    [InlineData("Ctrl+10")]
    [InlineData("Ctrl+VK256")]
    [InlineData("Ctrl+VK65535")]
    [InlineData("Ctrl+VK65536")]
    [InlineData("Ctrl+VK99999999999")]
    [InlineData("Ctrl+VK2147483647")]
    [InlineData("Ctrl+VK2147483648")]
    [InlineData("Ctrl+VK4294967361")]
    [InlineData("Ctrl+VK-1")]
    [InlineData("Ctrl+VK1.0")]
    [InlineData("Ctrl+VK1,0")]
    [InlineData("Ctrl+VK0x41")]
    [InlineData("Ctrl+VK41h")]
    [InlineData("Ctrl+VK٦٥")]
    [InlineData("Ctrl+VK６５")]
    [InlineData("Ctrl+V K65")]
    [InlineData("Ctrl＋A")]
    [InlineData("Ctrl+A\u200B")]
    [InlineData("Ctrl+\0A")]
    [InlineData("Ctrl+A\0")]
    [InlineData("Ctrl+VK5\0")]
    [InlineData("Ctrl+VK186\0\0")]
    [InlineData("\0")]
    [InlineData("Ctrl+\uD83D\uDE00")]
    [InlineData("Ctrl+\uD83D")]
    [InlineData("Ctrl,Alt,A")]
    [InlineData("Ctrl+Alt;A")]
    [InlineData("<Ctrl>+A")]
    [InlineData("^A")]
    public void TryParse_RejectsNastyInput(string text)
    {
        Assert.False(HotkeyGesture.TryParse(text, out var gesture));
        Assert.Equal(default, gesture);
    }

    [Fact]
    public void TryParse_VeryLongInput_AnswersWithoutThrowing()
    {
        Assert.False(HotkeyGesture.TryParse(new string('A', 10_000), out _));
        Assert.False(HotkeyGesture.TryParse(new string('+', 10_000), out _));
        Assert.False(HotkeyGesture.TryParse(new string(' ', 10_000), out _));
        Assert.False(HotkeyGesture.TryParse(string.Concat(Enumerable.Repeat("Ctrl+", 2_000)) + "A", out _));
        Assert.False(HotkeyGesture.TryParse(string.Concat(Enumerable.Repeat("Ctrl+Alt+Shift+Win+", 600)) + "A", out _));
        Assert.False(HotkeyGesture.TryParse("Ctrl+VK" + new string('9', 10_000), out _));
        Assert.False(HotkeyGesture.TryParse("Ctrl+" + new string('İ', 10_000), out _));
        Assert.Equal(new HotkeyGesture(Control, 0x41), Parse(new string(' ', 5_000) + "Ctrl+A" + new string(' ', 5_000)));
    }

    /// <summary>Kullanıcının yazabileceği hiçbir metin istisna fırlatmamalı; okunabilen her şey aynı biçimde geri yazılabilmeli.</summary>
    [Fact]
    public void TryParse_RandomText_NeverThrows_AndWhatParsesRoundTrips()
    {
        string[] pieces =
        [
            "Ctrl", "Control", "Alt", "Shift", "Win", "Windows", "+", "+", "+", " ", "A", "i", "I", "İ", "ı", "Z", "7", "F", "F13", "Num", "Num5",
            "VK", "vk", "186", "0", "255", "-", "Boşluk", "Sekme", "Sil", "SİL", "Space", "Tab", "Delete", "Esc", "\0", "\t", "\u00A0", "ß", "ſ",
        ];
        var random = new Random(20261228);
        for (var i = 0; i < 20_000; i++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 8)).Select(_ => pieces[random.Next(pieces.Length)]));
            if (!HotkeyGesture.TryParse(text, out var gesture))
            {
                Assert.Equal(default, gesture);
                continue;
            }
            Assert.InRange(gesture.Key, 1, 254);
            Assert.Equal(gesture, Parse(gesture.ToString()));
            Assert.NotEmpty(gesture.Display());
            Assert.Equal(ExpectedValid((int)gesture.Modifiers, gesture.Key), gesture.IsValid);
            _ = gesture.Warning;
        }
    }

    [Fact]
    public void EverythingWorksTheSame_UnderTurkishCulture() => UnderTurkishCulture(() =>
    {
        foreach (var gesture in EveryGesture())
        {
            var text = gesture.ToString();
            Assert.Equal(gesture, Parse(text.ToUpperInvariant()));
            Assert.Equal(gesture, Parse(text.ToLowerInvariant()));
        }
        Assert.Equal(new HotkeyGesture(Control | Shift | Win, 0x2D), Parse("windows+shift+control+insert"));
        Assert.Equal(new HotkeyGesture(Control | Shift | Win, 0x2D), Parse("WINDOWS+SHIFT+CONTROL+INSERT"));
        Assert.Equal(new HotkeyGesture(Control, 0x2C), Parse("ctrl+printscreen"));
        Assert.Equal(new HotkeyGesture(Control, 0x2C), Parse("CTRL+PRINTSCREEN"));
        Assert.Equal(new HotkeyGesture(Control, 0x2E), Parse("ctrl+sil"));
        Assert.Equal(new HotkeyGesture(Control, 0x2E), Parse("CTRL+SIL"));
        Assert.Equal(new HotkeyGesture(Control, 0xBA), Parse("ctrl+vk186"));
        Assert.Equal(new HotkeyGesture(Control, 0x69), Parse("CTRL+NUM9"));
        Assert.False(Parse("win+l").IsValid);
        Assert.False(Parse("ALT+SHIFT+TAB").IsValid);
        Assert.False(Parse("shift+i").IsValid);
        Assert.Equal(ProgramWarning, Parse("ctrl+i").Warning);
        Assert.Equal(WindowsWarning, Parse("WIN+I").Warning);
        Assert.Equal(AltGrWarning, Parse("ctrl+alt+i").Warning);
        Assert.Equal("Win+Ctrl+Alt+Shift+I", Parse("shift+alt+ctrl+win+i").ToString());
        Assert.Equal("Ctrl+Sayısal 1", Parse("ctrl+num1").Display());
        Assert.Equal("Ctrl+Tuş 1", new HotkeyGesture(Control, 1).Display());
        Assert.Equal("Ctrl+VK254", new HotkeyGesture(Control, 254).ToString());
    });

    [Fact]
    public void Display_LettersDigitsAndFunctionKeys_StayAsTheyAre()
    {
        for (var c = 'A'; c <= 'Z'; c++) Assert.Equal($"Ctrl+{c}", new HotkeyGesture(Control, c).Display());
        for (var d = '0'; d <= '9'; d++) Assert.Equal($"Ctrl+{d}", new HotkeyGesture(Control, d).Display());
        for (var f = 1; f <= 24; f++) Assert.Equal($"Ctrl+F{f}", new HotkeyGesture(Control, 0x6F + f).Display());
        for (var n = 0; n <= 9; n++) Assert.Equal($"Ctrl+Sayısal {n}", new HotkeyGesture(Control, 0x60 + n).Display());
    }

    /// <summary>Gösterimde değiştiriciler saklanan biçimle aynı sırada ve aynı adlarla yazılır; yalnızca tuş adı değişir.</summary>
    [Fact]
    public void Display_DiffersFromToString_OnlyInTheKeyName()
    {
        foreach (var gesture in EveryGesture())
        {
            string text = gesture.ToString(), shown = gesture.Display(_ => null);
            var prefix = text[..(text.LastIndexOf('+') + 1)];
            Assert.StartsWith(prefix, shown, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(shown[prefix.Length..]));
            Assert.DoesNotContain("VK", shown[prefix.Length..], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Display_UnnamedKey_UsesTheAppsNameAsGiven()
    {
        Assert.Equal("Ctrl+Ö", new HotkeyGesture(Control, 186).Display(_ => "Ö"));
        Assert.Equal("Win+Shift+ı", new HotkeyGesture(Win | Shift, 222).Display(_ => "ı"));
        Assert.Equal("Ctrl+Alt++", new HotkeyGesture(Control | Alt, 187).Display(_ => "+"));
        Assert.Equal("Ctrl+Tuş 186", new HotkeyGesture(Control, 186).Display(null));
    }

    [Fact]
    public void InvalidGestures_CanStillBeWrittenAndShown()
    {
        HotkeyGesture[] odd =
        [
            default, new(None, -1), new(None, int.MinValue), new(None, int.MaxValue), new(Control, 255), new(Control, 65536),
            new((HotkeyModifiers)(-1), 0x41), new((HotkeyModifiers)0x4000, 0x41), new((HotkeyModifiers)int.MaxValue, 0),
        ];
        foreach (var gesture in odd)
        {
            Assert.False(gesture.IsValid);
            Assert.Null(gesture.Warning);
            Assert.NotEmpty(gesture.ToString());
            Assert.NotEmpty(gesture.Display());
            Assert.NotEmpty(gesture.Display(_ => null));
        }
    }

    [Fact]
    public void IsValid_MatchesTheSpecRules_ForEveryModifierSetAndKey()
    {
        for (var modifiers = 0; modifiers <= 15; modifiers++)
            for (var key = -2; key <= 300; key++)
            {
                var gesture = new HotkeyGesture((HotkeyModifiers)modifiers, key);
                Assert.True(ExpectedValid(modifiers, key) == gesture.IsValid, $"{gesture} ({modifiers}, {key})");
            }
    }

    [Fact]
    public void IsValid_F13ToF24_NeedNoModifier_F1ToF12Do()
    {
        for (var f = 1; f <= 24; f++)
        {
            Assert.Equal(f >= 13, new HotkeyGesture(None, 0x6F + f).IsValid);
            Assert.True(new HotkeyGesture(Control, 0x6F + f).IsValid);
        }
    }

    [Theory]
    [InlineData("Ctrl+Alt+VK1", true)]
    [InlineData("Ctrl+Alt+VK254", true)]
    [InlineData("control + alt + sil", false)]
    [InlineData("Alt+Ctrl+Delete", false)]
    [InlineData("Alt+Ctrl+VK46", false)]
    [InlineData("alt+sekme", false)]
    [InlineData("Shift+Alt+VK9", false)]
    [InlineData("ALT+BOŞLUK", false)]
    [InlineData("alt+vk115", false)]
    [InlineData("Windows+l", false)]
    [InlineData("Shift+Ctrl+VK27", false)]
    public void IsValid_DoesNotDependOnHowTheGestureWasWritten(string text, bool expected) => Assert.Equal(expected, Parse(text).IsValid);

    /// <summary>Şartnamedeki üç uyarı kuralı; AltGr kuralında "VK…" yalnızca karakter tuşlarıdır (VK_OEM_*).</summary>
    [Fact]
    public void Warning_MatchesTheSpecRules_ForEveryModifierSetAndKey()
    {
        foreach (var gesture in EveryGesture())
        {
            int modifiers = (int)gesture.Modifiers, key = gesture.Key;
            bool letter = key is >= 0x41 and <= 0x5A, digit = key is >= 0x30 and <= 0x39;
            var character = key is (>= 0xBA and <= 0xC0) or (>= 0xDB and <= 0xDF) or 0xE2;
            var expected = !ExpectedValid(modifiers, key) ? null
                : modifiers == 3 && (letter || digit || character) ? AltGrWarning
                : modifiers is 8 or 12 && (letter || digit) ? WindowsWarning
                : modifiers is 2 or 6 && letter ? ProgramWarning
                : null;
            Assert.True(expected == gesture.Warning, $"{gesture}: {gesture.Warning}");
        }
    }
}

public class HotkeyMapTests
{
    private static readonly (string Id, string Default)[] Known =
    [
        ("island.toggle", "Ctrl+Alt+Space"),
        ("palette.open", "Ctrl+Shift+P"),
        ("timer.start", ""),
        ("app:notepad", ""),
    ];

    private static HotkeyGesture G(string text)
    {
        Assert.True(HotkeyGesture.TryParse(text, out var gesture), text);
        return gesture;
    }

    [Fact]
    public void Resolve_MissingId_UsesDefault()
    {
        Assert.Equal(G("Ctrl+Alt+Space"), HotkeyMap.Resolve(new Dictionary<string, string>(), "island.toggle", "Ctrl+Alt+Space"));
        Assert.Null(HotkeyMap.Resolve(new Dictionary<string, string>(), "timer.start", ""));
    }

    [Fact]
    public void Resolve_StoredValue_OverridesDefault()
    {
        var stored = new Dictionary<string, string> { ["island.toggle"] = "Win+Shift+K", ["timer.start"] = " ctrl + alt + t " };
        Assert.Equal(G("Win+Shift+K"), HotkeyMap.Resolve(stored, "island.toggle", "Ctrl+Alt+Space"));
        Assert.Equal(G("Ctrl+Alt+T"), HotkeyMap.Resolve(stored, "timer.start", ""));
    }

    /// <summary>Boş, okunamayan ya da kaydedilemeyen değer "kaldırıldı" demektir; varsayılana dönülmez.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Foo")]
    [InlineData("Ctrl+Shift")]
    [InlineData("Shift+A")]
    [InlineData("Win+L")]
    [InlineData("Ctrl+Alt+VK16")]
    public void Resolve_EmptyBrokenOrInvalidStoredValue_MeansRemoved(string value) =>
        Assert.Null(HotkeyMap.Resolve(new Dictionary<string, string> { ["island.toggle"] = value }, "island.toggle", "Ctrl+Alt+Space"));

    [Theory]
    [InlineData("Alt+F4")]
    [InlineData("K")]
    [InlineData("bozuk")]
    public void Resolve_InvalidDefault_IsNoHotkey(string fallback) =>
        Assert.Null(HotkeyMap.Resolve(new Dictionary<string, string>(), "island.toggle", fallback));

    [Fact]
    public void Effective_ListsResolvedGestures_InKnownOrder()
    {
        var stored = new Dictionary<string, string> { ["app:notepad"] = "Win+Shift+N", ["palette.open"] = "" };
        Assert.Equal(
            [("island.toggle", G("Ctrl+Alt+Space")), ("app:notepad", G("Win+Shift+N"))],
            HotkeyMap.Effective(stored, Known));
    }

    /// <summary>Win32 bir birleşimi yalnızca bir kez kaydeder.</summary>
    [Fact]
    public void Effective_SameGestureTwice_FirstKeepsIt()
    {
        var stored = new Dictionary<string, string> { ["timer.start"] = "Ctrl+Alt+Space", ["app:notepad"] = "ctrl+shift+p" };
        Assert.Equal(
            [("island.toggle", G("Ctrl+Alt+Space")), ("palette.open", G("Ctrl+Shift+P"))],
            HotkeyMap.Effective(stored, Known));
    }

    [Fact]
    public void Effective_IgnoresStoredIdsThatAreNoLongerKnown()
    {
        var stored = new Dictionary<string, string> { ["app:silinen"] = "Ctrl+Alt+Space", ["app:eski"] = "Win+Shift+E" };
        Assert.Equal(
            [("island.toggle", G("Ctrl+Alt+Space")), ("palette.open", G("Ctrl+Shift+P"))],
            HotkeyMap.Effective(stored, Known));
    }

    [Fact]
    public void Effective_IdListedTwice_AppearsOnce() =>
        Assert.Equal(
            [("island.toggle", G("Ctrl+Alt+Space"))],
            HotkeyMap.Effective(new Dictionary<string, string>(), [("island.toggle", "Ctrl+Alt+Space"), ("island.toggle", "Ctrl+Alt+Space")]));

    [Fact]
    public void Conflict_NamesTheOtherActionHoldingTheGesture()
    {
        var stored = new Dictionary<string, string> { ["app:notepad"] = "Win+Shift+N" };
        Assert.Equal("island.toggle", HotkeyMap.Conflict(stored, Known, "timer.start", G("Ctrl+Alt+Space")));
        Assert.Equal("app:notepad", HotkeyMap.Conflict(stored, Known, "timer.start", G("Win+Shift+N")));
        Assert.Null(HotkeyMap.Conflict(stored, Known, "timer.start", G("Ctrl+Alt+T")));
    }

    [Fact]
    public void Conflict_IgnoresTheActionItselfRemovedBindingsAndUnknownIds()
    {
        var stored = new Dictionary<string, string> { ["palette.open"] = "", ["app:silinen"] = "Win+Shift+E" };
        Assert.Null(HotkeyMap.Conflict(stored, Known, "island.toggle", G("Ctrl+Alt+Space")));
        Assert.Null(HotkeyMap.Conflict(stored, Known, "timer.start", G("Ctrl+Shift+P")));
        Assert.Null(HotkeyMap.Conflict(stored, Known, "timer.start", G("Win+Shift+E")));
    }

    /// <summary>İki eylem aynı birleşimi istiyorsa ikisi de birbirini görür; yalnızca kaybeden değil.</summary>
    [Fact]
    public void Conflict_IsReportedOnBothSidesOfADuplicate()
    {
        var stored = new Dictionary<string, string> { ["timer.start"] = "Ctrl+Alt+Space" };
        Assert.Equal("island.toggle", HotkeyMap.Conflict(stored, Known, "timer.start", G("Ctrl+Alt+Space")));
        Assert.Equal("timer.start", HotkeyMap.Conflict(stored, Known, "island.toggle", G("Ctrl+Alt+Space")));
    }

    [Fact]
    public void Assign_StoresCanonicalText()
    {
        var stored = new Dictionary<string, string>();
        HotkeyMap.Assign(stored, "island.toggle", G("shift+win+k"), "Ctrl+Alt+Space");
        HotkeyMap.Assign(stored, "timer.start", G("Ctrl+Alt+T"), "");
        Assert.Equal("Win+Shift+K", stored["island.toggle"]);
        Assert.Equal("Ctrl+Alt+T", stored["timer.start"]);
    }

    [Fact]
    public void Assign_DefaultGesture_RemovesTheOverride()
    {
        var stored = new Dictionary<string, string> { ["island.toggle"] = "Win+Shift+K", ["palette.open"] = "" };
        HotkeyMap.Assign(stored, "island.toggle", G("Ctrl+Alt+Space"), "ctrl + alt + space");
        HotkeyMap.Assign(stored, "palette.open", G("Ctrl+Shift+P"), "Ctrl+Shift+P");
        Assert.Empty(stored);
    }

    [Fact]
    public void Assign_Null_StoresEmptyTextOnlyWhenThereIsADefaultToOverride()
    {
        var stored = new Dictionary<string, string> { ["timer.start"] = "Ctrl+Alt+T" };
        HotkeyMap.Assign(stored, "island.toggle", null, "Ctrl+Alt+Space");
        HotkeyMap.Assign(stored, "timer.start", null, "");
        Assert.Equal(new Dictionary<string, string> { ["island.toggle"] = "" }, stored);
        Assert.Null(HotkeyMap.Resolve(stored, "island.toggle", "Ctrl+Alt+Space"));
    }

    /// <summary>Kaydedilemeyecek birleşim atanırsa kısayol kaldırılmış sayılır; ayarlara bozuk değer yazılmaz.</summary>
    [Fact]
    public void Assign_InvalidGesture_CountsAsRemoval()
    {
        var stored = new Dictionary<string, string> { ["timer.start"] = "Ctrl+Alt+T" };
        HotkeyMap.Assign(stored, "island.toggle", G("Win+L"), "Ctrl+Alt+Space");
        HotkeyMap.Assign(stored, "timer.start", G("Shift+A"), "");
        Assert.Equal(new Dictionary<string, string> { ["island.toggle"] = "" }, stored);
    }

    /// <summary>Varsayılanı kullanılamayan eylemde geçersiz kılınacak bir şey yoktur.</summary>
    [Fact]
    public void Assign_Null_WithUnusableDefault_RemovesTheKey()
    {
        var stored = new Dictionary<string, string> { ["island.toggle"] = "Ctrl+Alt+T" };
        HotkeyMap.Assign(stored, "island.toggle", null, "Alt+F4");
        Assert.Empty(stored);
    }

    [Fact]
    public void Assign_ThenResolve_GivesBackWhatWasAssigned()
    {
        var stored = new Dictionary<string, string>();
        foreach (var gesture in new HotkeyGesture?[] { G("Win+Shift+K"), null, G("Ctrl+Alt+Space"), G("Ctrl+Alt+VK186"), null })
        {
            HotkeyMap.Assign(stored, "island.toggle", gesture, "Ctrl+Alt+Space");
            Assert.Equal(gesture, HotkeyMap.Resolve(stored, "island.toggle", "Ctrl+Alt+Space"));
        }
    }    // ---- Bağımsız sınama ----

    /// <summary>Elle bozulmuş ayar dosyasında değer null gelebilir.</summary>
    [Fact]
    public void Resolve_NullStoredValueOrNullDefault_IsNoHotkey()
    {
        Assert.Null(HotkeyMap.Resolve(new Dictionary<string, string> { ["island.toggle"] = null! }, "island.toggle", "Ctrl+Alt+Space"));
        Assert.Null(HotkeyMap.Resolve(new Dictionary<string, string>(), "island.toggle", null!));
        Assert.Empty(HotkeyMap.Effective(new Dictionary<string, string> { ["a"] = null! }, [("a", "Ctrl+Alt+A"), ("b", null!)]));
    }

    [Fact]
    public void Resolve_VeryLongOrStrangeStoredValue_IsNoHotkey()
    {
        foreach (var value in new[] { new string('+', 10_000), new string('A', 10_000), "Ctrl+VK" + new string('9', 10_000), "\0", "Ctrl+İ", "Ctrl+VK186\0" })
            Assert.Null(HotkeyMap.Resolve(new Dictionary<string, string> { ["island.toggle"] = value }, "island.toggle", "Ctrl+Alt+Space"));
    }

    [Fact]
    public void Resolve_IdsAreMatchedExactly()
    {
        var stored = new Dictionary<string, string> { ["Island.Toggle"] = "Win+Shift+K" };
        Assert.Equal(G("Ctrl+Alt+Space"), HotkeyMap.Resolve(stored, "island.toggle", "Ctrl+Alt+Space"));
    }

    [Fact]
    public void Resolve_ReadsLowerCaseText_UnderTurkishCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            var stored = new Dictionary<string, string> { ["island.toggle"] = "ctrl+shift+i", ["palette.open"] = "WIN+SHIFT+INSERT" };
            Assert.Equal(new HotkeyGesture(Control | Shift, 0x49), HotkeyMap.Resolve(stored, "island.toggle", ""));
            Assert.Equal(new HotkeyGesture(Win | Shift, 0x2D), HotkeyMap.Resolve(stored, "palette.open", ""));
            Assert.Equal("island.toggle", HotkeyMap.Conflict(stored, Known, "timer.start", new HotkeyGesture(Control | Shift, 0x49)));
            HotkeyMap.Assign(stored, "timer.start", G("win+alt+i"), "");
            Assert.Equal("Win+Alt+I", stored["timer.start"]);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void Effective_NothingKnownOrNothingStored()
    {
        Assert.Empty(HotkeyMap.Effective(new Dictionary<string, string> { ["island.toggle"] = "Win+Shift+K" }, []));
        Assert.Equal(
            [("island.toggle", G("Ctrl+Alt+Space")), ("palette.open", G("Ctrl+Shift+P"))],
            HotkeyMap.Effective(new Dictionary<string, string>(), Known));
    }

    /// <summary>Kaldırılmış ya da bozuk kayıt birleşimi tutmaz; sıradaki eylem onu alabilir.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("bozuk")]
    [InlineData("Shift+A")]
    [InlineData("Win+Shift+K")]
    public void Effective_GestureGivenUpByTheFirst_GoesToTheNext(string first)
    {
        var stored = new Dictionary<string, string> { ["timer.start"] = "Ctrl+Alt+Boşluk", ["island.toggle"] = first };
        var effective = HotkeyMap.Effective(stored, Known);
        Assert.Contains(("timer.start", G("Ctrl+Alt+Space")), effective);
        Assert.DoesNotContain(effective, e => e.Id == "island.toggle" && e.Gesture == G("Ctrl+Alt+Space"));
    }

    [Fact]
    public void Effective_OrderFollowsKnown_NotTheOrderOfStoredEntries()
    {
        var stored = new Dictionary<string, string>
        {
            ["app:notepad"] = "Win+Shift+N", ["timer.start"] = "Ctrl+Alt+T", ["palette.open"] = "Ctrl+Alt+P", ["island.toggle"] = "Ctrl+Alt+I",
        };
        Assert.Equal(["island.toggle", "palette.open", "timer.start", "app:notepad"], HotkeyMap.Effective(stored, Known).Select(e => e.Id));
        Assert.Equal(
            ["app:notepad", "timer.start", "palette.open", "island.toggle"],
            HotkeyMap.Effective(stored, Known.Reverse()).Select(e => e.Id));
    }

    [Fact]
    public void Effective_NeverRepeatsAGesture_AndEveryGestureIsValid()
    {
        (string Id, string Default)[] known =
        [
            ("a", "Ctrl+Alt+A"), ("b", "ctrl + alt + a"), ("c", "Alt+Ctrl+VK65"), ("d", "Alt+F4"), ("e", "Shift+E"), ("f", "F13"),
            ("g", "Control+Alt+Boşluk"), ("h", "Ctrl+Alt+Space"), ("i", ""), ("j", "Win+Shift+J"),
        ];
        var stored = new Dictionary<string, string> { ["i"] = "F13", ["j"] = "Ctrl+Alt+A", ["yok"] = "Win+Shift+J" };
        var effective = HotkeyMap.Effective(stored, known);
        Assert.Equal([("a", G("Ctrl+Alt+A")), ("f", G("F13")), ("g", G("Ctrl+Alt+Space"))], effective);
        Assert.All(effective, e => Assert.True(e.Gesture.IsValid));
        Assert.Equal(effective.Count, effective.Select(e => e.Gesture).Distinct().Count());
    }

    [Fact]
    public void Conflict_ForAnInvalidGesture_IsNull()
    {
        var stored = new Dictionary<string, string> { ["timer.start"] = "Shift+A", ["app:notepad"] = "Win+L" };
        Assert.Null(HotkeyMap.Conflict(stored, Known, "island.toggle", G("Shift+A")));
        Assert.Null(HotkeyMap.Conflict(stored, Known, "island.toggle", G("Win+L")));
        Assert.Null(HotkeyMap.Conflict(stored, Known, "island.toggle", default));
    }

    /// <summary>Henüz listede olmayan (yeni eklenen) eylem için de sorulabilir.</summary>
    [Fact]
    public void Conflict_ForAnIdThatIsNotKnown_StillNamesTheHolder()
    {
        Assert.Equal("palette.open", HotkeyMap.Conflict(new Dictionary<string, string>(), Known, "app:yeni", G("Ctrl+Shift+P")));
        Assert.Null(HotkeyMap.Conflict(new Dictionary<string, string>(), [], "app:yeni", G("Ctrl+Shift+P")));
    }

    [Fact]
    public void Conflict_FollowsAssignments()
    {
        var stored = new Dictionary<string, string>();
        Assert.Equal("island.toggle", HotkeyMap.Conflict(stored, Known, "timer.start", G("Ctrl+Alt+Space")));

        HotkeyMap.Assign(stored, "island.toggle", null, "Ctrl+Alt+Space");
        Assert.Null(HotkeyMap.Conflict(stored, Known, "timer.start", G("Ctrl+Alt+Space")));

        HotkeyMap.Assign(stored, "timer.start", G("Ctrl+Alt+Space"), "");
        Assert.Equal("timer.start", HotkeyMap.Conflict(stored, Known, "island.toggle", G("Ctrl+Alt+Space")));
        Assert.Equal([("palette.open", G("Ctrl+Shift+P")), ("timer.start", G("Ctrl+Alt+Space"))], HotkeyMap.Effective(stored, Known));

        HotkeyMap.Assign(stored, "timer.start", null, "");
        HotkeyMap.Assign(stored, "island.toggle", G("Ctrl+Alt+Space"), "Ctrl+Alt+Space");
        Assert.Empty(stored);
        Assert.Equal("island.toggle", HotkeyMap.Conflict(stored, Known, "timer.start", G("Ctrl+Alt+Space")));
    }

    [Fact]
    public void Assign_Default_WhenNothingIsStored_StoresNothing()
    {
        var stored = new Dictionary<string, string>();
        HotkeyMap.Assign(stored, "island.toggle", G("Ctrl+Alt+Space"), "Ctrl+Alt+Space");
        HotkeyMap.Assign(stored, "island.toggle", G("Ctrl+Alt+Space"), "Control + Alt + Boşluk");
        HotkeyMap.Assign(stored, "timer.start", null, "");
        HotkeyMap.Assign(stored, "timer.start", null, "   ");
        Assert.Empty(stored);
    }

    [Fact]
    public void Assign_Null_Twice_StaysRemoved_AndLeavesOtherIdsAlone()
    {
        var stored = new Dictionary<string, string> { ["palette.open"] = "Win+Shift+P", ["app:silinen"] = "Win+Shift+E" };
        HotkeyMap.Assign(stored, "island.toggle", null, "Ctrl+Alt+Space");
        HotkeyMap.Assign(stored, "island.toggle", null, "Ctrl+Alt+Space");
        Assert.Equal(
            new Dictionary<string, string> { ["palette.open"] = "Win+Shift+P", ["app:silinen"] = "Win+Shift+E", ["island.toggle"] = "" },
            stored);
    }

    [Fact]
    public void Assign_WritesTheCanonicalEnglishForm_NotWhatWasTyped()
    {
        var stored = new Dictionary<string, string>();
        HotkeyMap.Assign(stored, "a", G("shift + control + boşluk"), "");
        HotkeyMap.Assign(stored, "b", G("windows+alt+SEKME"), "");
        HotkeyMap.Assign(stored, "c", G("alt+ctrl+vk65"), "");
        HotkeyMap.Assign(stored, "d", G("ctrl+alt+vk186"), "");
        Assert.Equal(
            new Dictionary<string, string> { ["a"] = "Ctrl+Shift+Space", ["b"] = "Win+Alt+Tab", ["c"] = "Ctrl+Alt+A", ["d"] = "Ctrl+Alt+VK186" },
            stored);
    }

    [Fact]
    public void Assign_ThenResolve_RoundTripsEveryValidGesture()
    {
        var stored = new Dictionary<string, string>();
        for (var modifiers = 0; modifiers <= 15; modifiers++)
            for (var key = 1; key <= 254; key++)
            {
                var gesture = new HotkeyGesture((HotkeyModifiers)modifiers, key);
                HotkeyMap.Assign(stored, "x", gesture, "Ctrl+Alt+Space");
                Assert.Equal(gesture.IsValid ? gesture : null, HotkeyMap.Resolve(stored, "x", "Ctrl+Alt+Space"));
                Assert.True(!stored.TryGetValue("x", out var text) || text == "" || text == gesture.ToString(), text);
            }
    }
}
