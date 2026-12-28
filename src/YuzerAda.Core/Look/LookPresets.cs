using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Look;

/// <summary>Hazır renk takımları; ilki uygulamanın başlangıç görünümüdür.</summary>
public static class LookPresets
{
    public static IReadOnlyList<SavedLook> All { get; } =
    [
        new() { Name = "Gece" },
        Look("Lacivert", "#0B1730", "#5CC8FF", "#101F3D"),
        Look("Orman", "#0E1F18", "#7FE3A1", "#142A20"),
        Look("Gün batımı", "#2A1220", "#FF9E6D", "#33182A"),
        Look("Mor", "#1B1230", "#C39BFF", "#241A3D"),
        Look("Grafit", "#26282D", "#FFD166", "#2E3036"),
        Look("Kâğıt", "#F6F3EC", "#B4532A", "#FBF9F4"),
        Look("Buz", "#EAF2FA", "#1F6FD6", "#F4F9FE"),
    ];

    private static SavedLook Look(string name, string island, string accent, string widget) =>
        new() { Name = name, Colors = new LookColors { Island = island, Accent = accent, Widget = widget, TintWidgets = true } };
}
