using System.Windows;
using System.Windows.Media;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Themes;

internal static class ThemeManager
{
    /// <summary>Saydamlık yalnızca zemine uygulanır; yazılar her zaman okunur kalır.</summary>
    public static void Apply(AppSettings settings)
    {
        var resources = Application.Current.Resources;
        resources.MergedDictionaries[0] = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Themes/{settings.Theme}.xaml"),
        };
        var panel = new LinearGradientBrush((Color)resources["PanelTop"], (Color)resources["PanelColor"], new Point(0, 0), new Point(0.35, 1))
        {
            Opacity = settings.Opacity,
        };
        panel.Freeze();
        resources["PanelBrush"] = panel;
    }
}
