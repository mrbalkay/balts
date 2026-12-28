using System.Globalization;
using YuzerAda.Core.Layout;
using YuzerAda.Core.Look;

namespace YuzerAda.Core.Capture;

/// <summary>Görüntü alındıktan sonra ne olacağı.</summary>
public enum ShotTarget { Editor, Clipboard, File, ClipboardAndFile }

public sealed class ShotSettings
{
    public ShotTarget Target { get; set; }

    /// <summary>Boşsa Resimler\Ekran Görüntüleri.</summary>
    public string Folder { get; set; } = "";

    /// <summary>Kapalıyken ada çekim anında görünmez olur.</summary>
    public bool ShowIsland { get; set; }

    /// <summary>"Son bölge" için: ekran pikseli olarak x, y, genişlik, yükseklik.</summary>
    public int[]? LastRegion { get; set; }

    /// <summary>Düzenleyicide son seçilen renk ve kalınlık.</summary>
    public string Color { get; set; } = "#E53935";
    public double Width { get; set; } = 4;

    internal void Normalize()
    {
        if (!Enum.IsDefined(Target)) Target = ShotTarget.Editor;
        Folder ??= "";
        if (LastRegion is not { Length: 4 } r || r[2] <= 0 || r[3] <= 0) LastRegion = null;
        if (Color is null || Rgb.Parse(Color) is null) Color = "#E53935";
        Width = double.IsFinite(Width) ? Math.Clamp(Width, 1, 20) : 4;
    }
}

public static class ShotFiles
{
    /// <summary>"Ekran 2026-12-28 14.30.05.png"; aynı saniyede ikinci görüntüye sıra eklenir.</summary>
    public static string Name(DateTime now, Func<string, bool> exists)
    {
        var stem = "Ekran " + now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture);
        var name = stem + ".png";
        for (var i = 2; exists(name); i++) name = $"{stem} ({i}).png";
        return name;
    }

    /// <summary>Saklanan bölgenin bugünkü ekranlara düşen kısmı; ekran çıkarıldıysa null.</summary>
    public static Box? LastRegion(ShotSettings settings, Box screen)
    {
        if (settings.LastRegion is not [var x, var y, var w, var h]) return null;
        var area = ShotMath.Intersect(new Box(x, y, w, h), screen);
        return area.Width >= 1 && area.Height >= 1 ? area : null;
    }

    /// <summary>Noktayı içeren ilk pencere; liste en üstteki pencereden başlar.</summary>
    public static Box? WindowAt(IReadOnlyList<Box> windows, Dot p)
    {
        foreach (var w in windows)
            if (p.X >= w.X && p.X < w.Right && p.Y >= w.Y && p.Y < w.Bottom) return w;
        return null;
    }
}
