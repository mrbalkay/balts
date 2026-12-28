using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using YuzerAda.Core.Clocks;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Widgets;

/// <summary>Seçilen şehirlerin saati ve buraya göre farkı.</summary>
public partial class WorldWidget : UserControl
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private string _shown = "";

    public WorldWidget(AppSettings settings, Action save)
    {
        (_settings, _save) = (settings, save);
        InitializeComponent();
        _timer.Tick += (_, _) => Render();
        Loaded += (_, _) =>
        {
            Render();
            _timer.Start();
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>Yazılar dakikada bir değişir; değişmediyse satırlar yeniden kurulmaz.</summary>
    private void Render()
    {
        var now = DateTimeOffset.UtcNow;
        var times = _settings.Cities.Select(WorldClock.Find).OfType<City>()
            .Select(c => WorldClock.At(c, now, TimeZoneInfo.Local) ?? new CityTime(c.Name, "–", "saat dilimi yok", true)).ToList();
        var signature = string.Join('|', times);
        if (signature == _shown) return;
        _shown = signature;
        EmptyText.Visibility = times.Count == 0 && EditView.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
        Rows.Children.Clear();
        foreach (var time in times) Rows.Children.Add(Row(time));
    }

    private static DockPanel Row(CityTime time)
    {
        var clock = new TextBlock { Text = time.Time, FontSize = 19, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        clock.SetResourceReference(TextBlock.FontFamilyProperty, "UiDisplayFont");
        DockPanel.SetDock(clock, Dock.Right);
        var sky = new TextBlock { Text = time.IsDay ? "\uE706" : "\uE708", FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 12, Margin = new Thickness(2, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
        sky.SetResourceReference(TextBlock.ForegroundProperty, time.IsDay ? "SunBrush" : "StormBrush");
        DockPanel.SetDock(sky, Dock.Left);
        var note = new TextBlock { Text = time.Note, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
        note.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        return new DockPanel
        {
            Margin = new Thickness(0, 0, 10, 7),
            Children = { clock, sky, new StackPanel { Children = { new TextBlock { Text = time.Name, TextTrimming = TextTrimming.CharacterEllipsis }, note } } },
        };
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        var on = EditView.Visibility != Visibility.Visible;
        EditView.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        TimesView.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        EditButton.Content = on ? "Tamam" : "Seç";
        Query.Text = "";
        _shown = "?";
        Render();
        ShowChoices();
        if (on) Query.Focus();
    }

    private void OnQuery(object sender, TextChangedEventArgs e) => ShowChoices();

    private void OnQueryKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Query.Text.Trim().Length == 0 || Matches().FirstOrDefault() is not { } first) return;
        e.Handled = true;
        Toggle(first);
        Query.Clear();
    }

    private IEnumerable<City> Matches()
    {
        var text = PaletteSearch.Fold(Query.Text.Trim());
        // Yazı yokken seçilmişler üstte durur; kaldırmak için aranmaları gerekmez.
        return WorldClock.All.Where(c => PaletteSearch.Fold(c.Name).Contains(text, StringComparison.Ordinal))
            .OrderByDescending(c => text.Length == 0 ? _settings.Cities.Contains(c.Name) : PaletteSearch.Fold(c.Name).StartsWith(text, StringComparison.Ordinal));
    }

    private void ShowChoices()
    {
        LimitText.Text = _settings.Cities.Count >= WorldClock.Limit ? $"En çok {WorldClock.Limit} şehir seçilebilir." : "";
        Choices.Children.Clear();
        foreach (var city in Matches()) Choices.Children.Add(WidgetChoice.Create(this, city.Name, _settings.Cities.Contains(city.Name), () => Toggle(city)));
    }

    private void Toggle(City city)
    {
        if (!_settings.Cities.Remove(city.Name))
        {
            if (_settings.Cities.Count >= WorldClock.Limit) return;
            _settings.Cities.Add(city.Name);
        }
        _save();
        ShowChoices();
    }
}
