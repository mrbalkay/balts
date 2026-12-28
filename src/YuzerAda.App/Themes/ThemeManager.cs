using System.Windows;
using System.Windows.Media;
using YuzerAda.Core.Look;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Themes;

/// <summary>Tema ile kullanıcının seçtiği renkleri ve yazı tipini uygulama kaynaklarına yazar.</summary>
internal static class ThemeManager
{
    private const string TextFont = "Segoe UI Variable Text, Segoe UI";
    private const string DisplayFont = "Segoe UI Variable Display, Segoe UI";
    private static readonly string[] OwnColors = ["Clock", "System", "Notes", "Todo", "Agenda", "World", "Rates"];
    private static readonly string[] OtherBrushes = ["Sun", "Rain", "Cloud", "Snow", "Storm"];
    private static AppTheme? _loaded;

    /// <summary>
    /// Saydamlık yalnızca zemine uygulanır; yazılar her zaman okunur kalır. Bütün değerler tek sözlükte değişir:
    /// her kaynak değişikliği açık pencerelerin hepsini baştan dolaştırır.
    /// </summary>
    public static void Apply(AppSettings settings)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var colors = settings.Look.Colors;
        // Kendi zeminini seçen, onun üstünde okunan yazıları da alır.
        var theme = Rgb.Parse(colors.Widget) is { } own ? own.IsLight ? AppTheme.Light : AppTheme.Dark : settings.Theme;
        if (_loaded != theme)
        {
            dictionaries[0] = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Themes/{theme}.xaml") };
            _loaded = theme;
        }

        var look = new ResourceDictionary();
        AddWidgets(look, dictionaries[0], settings);
        AddIsland(look, settings.Look);
        look["UiFont"] = Font(settings.Look.Font, TextFont);
        look["UiDisplayFont"] = Font(settings.Look.Font, DisplayFont);
        if (dictionaries.Count > 1) dictionaries[1] = look;
        else dictionaries.Add(look);
    }

    private static FontFamily Font(string name, string standard) => new(name.Length == 0 ? standard : $"{name}, {standard}");

    private static void AddWidgets(ResourceDictionary look, ResourceDictionary theme, AppSettings settings)
    {
        var colors = settings.Look.Colors;
        var (top, bottom) = ((Color)theme["PanelTop"], (Color)theme["PanelColor"]);
        var back = new Rgb(bottom.R, bottom.G, bottom.B);
        if (Rgb.Parse(colors.Widget) is { } own)
        {
            back = own;
            (top, bottom) = (ToColor(own.Mix(Rgb.White, own.IsLight ? 0.5 : 0.07)), ToColor(own));
            look["PanelTop"] = top;
            look["PanelColor"] = bottom;
            // Temanın renkleri kendi zeminine göre seçilmiştir; başka zeminde okunmayanlar düzeltilir.
            foreach (var key in OwnColors.Concat(OtherBrushes).Select(k => k + "Brush").Append("WarnBrush").Append("DangerBrush").Append("AccentBrush"))
                look[key] = Brush(FromBrush(theme[key]).ReadableOn(own));
            look["MutedBrush"] = Brush(own.TextColor.Mix(own, 0.35).ReadableOn(own));
        }

        var panel = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0.35, 1)) { Opacity = settings.Opacity };
        panel.Freeze();
        look["PanelBrush"] = panel;
        look["PanelTextBrush"] = Brush(back); // Vurgu renginin üstündeki yazı; saydamlıktan etkilenmez.

        var accent = (Rgb.Parse(colors.Accent) ?? Rgb.White).ReadableOn(back);
        if (colors.Accent != new LookColors().Accent) look["AccentBrush"] = Brush(accent);
        if (!colors.TintWidgets) return;
        look["AccentBrush"] = Brush(accent);
        look["OnAccentBrush"] = Brush(accent.TextColor);
        var glow = new RadialGradientBrush(ToColor(accent, back.IsLight ? (byte)0x3C : (byte)0x55), ToColor(accent, 0))
        {
            GradientOrigin = new Point(0.95, 0), Center = new Point(0.95, 0), RadiusX = 0.95, RadiusY = 0.8,
        };
        glow.Freeze();
        foreach (var name in OwnColors)
        {
            look[name + "Brush"] = Brush(accent);
            look[name + "Glow"] = glow;
        }
    }

    private static void AddIsland(ResourceDictionary look, LookSettings settings)
    {
        var back = Rgb.Parse(settings.Colors.Island) ?? Rgb.Black;
        var accent = Rgb.Parse(settings.Colors.Accent) ?? Rgb.White;
        var text = back.TextColor;
        look["IslandBack"] = Brush(back, (byte)Math.Round(settings.IslandOpacity * 255));
        look["IslandText"] = Brush(text);
        look["IslandFill"] = Brush(text, 0x17);
        look["IslandButton"] = Brush(text, 0x26);
        look["IslandHover"] = Brush(text, 0x4D);
        look["IslandSelected"] = Brush(text, 0x66);
        look["IslandTrack"] = Brush(text, 0x40);
        look["IslandEdge"] = Brush(text, 0x2E);
        look["IslandHandleEdge"] = Brush(text, 0x59); // Gizli adanın çizgisi yalnızca kenarıyla seçilir.
        look["IslandMuted"] = Brush(text, 0xB3);
        look["IslandIdle"] = Brush(text, 0x80);
        look["IslandAccent"] = Brush(accent.ReadableOn(back));
        look["IslandBadge"] = Brush(accent);
        look["IslandBadgeText"] = Brush(accent.TextColor);
        foreach (var (name, color) in new[] { ("Timer", "#FFB454"), ("Warn", "#FFB454"), ("Break", "#78E6AA"), ("Good", "#5EE0B0"), ("Bad", "#FF6B6B"), ("Agenda", "#6FE3F2") })
            look["Island" + name] = Brush(Rgb.Parse(color)!.Value.ReadableOn(back));
    }

    private static Rgb FromBrush(object brush) => ((SolidColorBrush)brush).Color is var c ? new Rgb(c.R, c.G, c.B) : default;

    public static Color ToColor(Rgb c, byte alpha = 255) => Color.FromArgb(alpha, c.R, c.G, c.B);

    public static SolidColorBrush Brush(Rgb c, byte alpha = 255)
    {
        var brush = new SolidColorBrush(ToColor(c, alpha));
        brush.Freeze();
        return brush;
    }
}
