using YuzerAda.Core.Look;

namespace YuzerAda.Core.Settings;

/// <summary>Adanın sekmeleri; sıraları ve görünürlükleri LookSettings.Tabs'tadır.</summary>
public enum IslandTab { Home, Notifications, Shelf, Clipboard, Apps, Widgets, Tools }

public sealed class TabLook
{
    public IslandTab Tab { get; set; }
    public bool Visible { get; set; } = true;
}

/// <summary>Bir renk takımı; renkler "#RRGGBB" biçimindedir.</summary>
public sealed record LookColors
{
    public string Island { get; init; } = "#000000";
    public string Accent { get; init; } = "#7AA2FF";

    /// <summary>Widget kartlarının zemini; null ise seçili temanınki.</summary>
    public string? Widget { get; init; }

    /// <summary>Widget'lar kendi renkleri yerine vurgu rengini kullanır.</summary>
    public bool TintWidgets { get; init; }

    internal LookColors Clean()
    {
        var initial = new LookColors();
        return this with
        {
            Island = (Rgb.Parse(Island) ?? Rgb.Parse(initial.Island)).ToString()!,
            Accent = (Rgb.Parse(Accent) ?? Rgb.Parse(initial.Accent)).ToString()!,
            Widget = Rgb.Parse(Widget)?.ToString(),
        };
    }
}

/// <summary>Kullanıcının adıyla sakladığı renk takımı.</summary>
public sealed class SavedLook
{
    public string Name { get; set; } = "";
    public LookColors Colors { get; set; } = new();
}

/// <summary>Görünüm penceresinden değişen her şey.</summary>
public sealed class LookSettings
{
    public const int MaxSaved = 12;
    public const double MaxCorners = 28;

    public LookColors Colors { get; set; } = new();

    /// <summary>Yazı tipi ailesi; boşsa Windows'un yazı tipi.</summary>
    public string Font { get; set; } = "";

    /// <summary>Adanın yazılarıyla birlikte büyüklüğü.</summary>
    public double IslandScale { get; set; } = 1;

    /// <summary>Yalnızca zeminin saydamlığı; yazılar etkilenmez.</summary>
    public double IslandOpacity { get; set; } = 1;

    public double Corners { get; set; } = MaxCorners;

    /// <summary>Kapalı adada saatin yanında çıkanlar.</summary>
    public bool ShowMedia { get; set; } = true;
    public bool ShowUnread { get; set; } = true;
    public bool ShowMeeting { get; set; } = true;
    public bool ShowDown { get; set; } = true;

    /// <summary>Yaylı büyüme, savrulma ve yumuşak geçişler; kapalıyken yalnızca kısa bir belirme kalır.</summary>
    public bool FluidMotion { get; set; } = true;

    public List<TabLook> Tabs { get; set; } = [];
    public List<SavedLook> Saved { get; set; } = [];

    /// <summary>Elle düzenlenmiş veya eski dosyadaki eksik ve sınır dışı değerleri düzeltir.</summary>
    public void Normalize()
    {
        Colors = (Colors ?? new()).Clean();
        Font = (Font ?? "").Trim();
        IslandScale = Limit(IslandScale, 0.8, 1.5);
        IslandOpacity = Limit(IslandOpacity, 0.4, 1);
        Corners = Limit(Corners, 0, MaxCorners);
        Tabs = (Tabs ?? []).Where(t => t is not null && Enum.IsDefined(t.Tab)).DistinctBy(t => t.Tab).ToList();
        foreach (var tab in Enum.GetValues<IslandTab>())
        {
            if (Tabs.All(t => t.Tab != tab)) Tabs.Add(new TabLook { Tab = tab });
        }
        Tabs.Find(t => t.Tab == IslandTab.Home)!.Visible = true;
        Saved = (Saved ?? []).Where(s => !string.IsNullOrWhiteSpace(s?.Name)).DistinctBy(s => Key(s.Name)).Take(MaxSaved)
            .Select(s => new SavedLook { Name = s.Name.Trim(), Colors = (s.Colors ?? new()).Clean() }).ToList();
    }

    /// <summary>Sekmeyi sırada bir yana kaydırır; kenardaysa false.</summary>
    public bool Move(IslandTab tab, int by)
    {
        if (Tabs.Count == 0) Normalize();
        var from = Tabs.FindIndex(t => t.Tab == tab);
        var to = from + by;
        if (from < 0 || to < 0 || to >= Tabs.Count) return false;
        (Tabs[from], Tabs[to]) = (Tabs[to], Tabs[from]);
        return true;
    }

    /// <summary>Şimdiki renkleri adıyla saklar; aynı adlı olan değişir. Ad boşsa ya da yer yoksa false.</summary>
    public bool Save(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return false;
        if (Saved.Find(s => Key(s.Name) == Key(name)) is { } same)
        {
            same.Colors = Colors;
            return true;
        }
        if (Saved.Count >= MaxSaved) return false;
        Saved.Add(new SavedLook { Name = name, Colors = Colors });
        return true;
    }

    /// <summary>Başlangıç görünümü; saklanan renk takımları kalır.</summary>
    public void Reset()
    {
        var initial = new LookSettings();
        (Colors, Font, IslandScale, IslandOpacity, Corners) = (initial.Colors, initial.Font, initial.IslandScale, initial.IslandOpacity, initial.Corners);
        (ShowMedia, ShowUnread, ShowMeeting, ShowDown, FluidMotion) = (true, true, true, true, true);
        Tabs = [];
        Normalize();
    }

    private static string Key(string name) => name.Trim().ToUpper(Display.Format.Turkish);

    private static double Limit(double value, double min, double max) => double.IsFinite(value) ? Math.Clamp(value, min, max) : 1;
}
