using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace YuzerAda.App.Widgets;

/// <summary>Widget'ın seçim listesindeki işaretlenebilir satır.</summary>
internal static class WidgetChoice
{
    public static Button Create(FrameworkElement host, string name, bool isOn, Action toggle)
    {
        var mark = new TextBlock { Text = isOn ? "\uE73E" : "", Width = 18, FontSize = 11, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), VerticalAlignment = VerticalAlignment.Center };
        mark.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        var button = new Button
        {
            Style = (Style)host.FindResource("LinkButton"), Padding = new Thickness(4, 3, 6, 3), Margin = new Thickness(0, 0, 8, 0), HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { mark, new TextBlock { Text = name } } },
        };
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetItemStatus(button, isOn ? "seçili" : "seçili değil");
        button.Click += (_, _) => toggle();
        return button;
    }
}
