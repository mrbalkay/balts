using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace YuzerAda.App.Widgets;

/// <summary>
/// Widget'ın kartı: geçişli zemin, widget'ın kendi rengindeki köşe ışıltısı ve ince ışıklı kenar.
/// Hepsi fırçayla çizilir; resim ve bulanıklık efekti yoktur, bellek ve işlemci harcamaz.
/// </summary>
internal static class WidgetCard
{
    /// <summary>Işıltının tema anahtarı ("RainGlow" gibi). Widget bunu sonradan değiştirebilir.</summary>
    public static readonly DependencyProperty GlowProperty = DependencyProperty.RegisterAttached(
        "Glow", typeof(string), typeof(WidgetCard), new PropertyMetadata(null, (d, _) => Apply(d)));

    private static readonly DependencyProperty GlowBorderProperty = DependencyProperty.RegisterAttached(
        "GlowBorder", typeof(Border), typeof(WidgetCard));

    public static string? GetGlow(DependencyObject d) => (string?)d.GetValue(GlowProperty);
    public static void SetGlow(DependencyObject d, string? value) => d.SetValue(GlowProperty, value);

    /// <summary>Kenar çizgisi içeriğin üstüne çizilir; kartın boyutu içeriğinkiyle aynı kalır.</summary>
    public static Border Wrap(UserControl content, double scale)
    {
        var radius = new CornerRadius(16 * scale);
        var glow = new Border { CornerRadius = radius, IsHitTestVisible = false };
        var edge = new Border { CornerRadius = radius, BorderThickness = new Thickness(1), IsHitTestVisible = false };
        edge.SetResourceReference(Border.BorderBrushProperty, "EdgeBrush");
        content.SetValue(GlowBorderProperty, glow);
        Apply(content);

        var card = new Border { CornerRadius = radius, Child = new Grid { Children = { glow, content, edge } } };
        card.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
        // Adanın içindeyken adanın yazı rengini almasın.
        card.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "TextBrush");
        return card;
    }

    private static void Apply(DependencyObject content)
    {
        if (content.GetValue(GlowBorderProperty) is not Border glow) return;
        if (GetGlow(content) is { } key) glow.SetResourceReference(Border.BackgroundProperty, key);
        else glow.Background = null;
    }
}
