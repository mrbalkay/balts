using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Shapes;

namespace YuzerAda.App.Island;

/// <summary>Araçlar listelerindeki tek satır: durum noktası, ad, soluk ayrıntı, durum yazısı ve düğmeler.</summary>
internal sealed class ToolRow
{
    // Adanın renkleriyle değişen kaynakların adları (ThemeManager).
    public const string Muted = "IslandMuted";
    public const string Idle = "IslandIdle";
    public const string Good = "IslandGood";
    public const string Bad = "IslandBad";
    public const string Warn = "IslandWarn";

    /// <param name="host">Stiller bunun kaynaklarından alınır.</param>
    public ToolRow(FrameworkElement host, string name, string detail, string status, string dot, bool colorStatus, double statusWidth, params Button[] buttons)
    {
        var panel = new DockPanel();
        foreach (var button in buttons)
        {
            DockPanel.SetDock(button, Dock.Right);
            panel.Children.Add(button);
        }
        var text = new TextBlock
        {
            Text = status, FontSize = 11.5, MaxWidth = statusWidth, Margin = new Thickness(8, 0, 2, 0),
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, colorStatus ? dot : Muted);
        DockPanel.SetDock(text, Dock.Right);
        panel.Children.Add(text);
        var circle = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        circle.SetResourceReference(Shape.FillProperty, dot);
        DockPanel.SetDock(circle, Dock.Left);
        panel.Children.Add(circle);

        // Ad ve ayrıntı tek yazıdır: yer daralınca önce ayrıntı kısalır.
        var label = new TextBlock { FontSize = 12.5, MinHeight = 22, Padding = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        label.Inlines.Add(new Run(name) { FontWeight = FontWeights.SemiBold });
        if (detail.Length > 0)
        {
            var run = new Run("  " + detail) { FontSize = 11 };
            run.SetResourceReference(TextElement.ForegroundProperty, Muted);
            label.Inlines.Add(run);
        }
        panel.Children.Add(label);
        View = new Border { Style = (Style)host.FindResource("Row"), Padding = new Thickness(10, 3, 3, 3), Child = panel };
    }

    public Border View { get; }

    public static Button Button(FrameworkElement host, string glyph, string tip, string name, Action click)
    {
        var button = new Button { Style = (Style)host.FindResource("GhostButton"), Content = glyph, FontSize = 9, Width = 22, Height = 22, MinWidth = 22, ToolTip = tip };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }
}
