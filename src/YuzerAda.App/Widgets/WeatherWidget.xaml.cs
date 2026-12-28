using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using YuzerAda.Core.Display;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Weather;

namespace YuzerAda.App.Widgets;

public partial class WeatherWidget : UserControl
{
    private static readonly TimeSpan Normal = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(5);

    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Func<WeatherClient> _createClient;
    private readonly DispatcherTimer _timer = new() { Interval = Normal };

    /// <summary>Widget gizlenip açılınca son hava durumu kaybolmasın diye uygulama boyunca yaşar.</summary>
    private static WeatherClient? _shared;

    private WeatherClient _client;

    public WeatherWidget(AppSettings settings, Action save, Func<WeatherClient> createClient)
    {
        (_settings, _save, _createClient, _client) = (settings, save, createClient, _shared ??= createClient());
        InitializeComponent();
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) =>
        {
            _timer.Start();
            // Ada her açıldığında yeniden indirilmesin.
            if (HasCity && _client.Last is { } last && DateTimeOffset.Now - last.FetchedAt < Fresh) Render(true);
            else await RefreshAsync();
        };
        Unloaded += (_, _) => _timer.Stop();
        ShowSearch(!HasCity);
    }

    private bool HasCity => _settings is { City: not null, Latitude: not null, Longitude: not null };

    private void ShowSearch(bool search)
    {
        SearchView.Visibility = search ? Visibility.Visible : Visibility.Collapsed;
        ReportView.Visibility = search ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = HasCity ? Visibility.Visible : Visibility.Collapsed;
        CityText.Text = _settings.City;
        SearchStatus.Text = "";
        Results.Children.Clear();
    }

    private async Task RefreshAsync()
    {
        if (_settings is not { City: not null, Latitude: { } lat, Longitude: { } lon }) return;
        var client = _client;
        var ok = await client.RefreshAsync(lat, lon);
        if (client != _client) return; // Beklerken şehir değişti.
        _timer.Interval = ok ? Normal : Retry;
        Render(ok);
    }

    private void Render(bool ok)
    {
        if (_client.Last is not { } r)
        {
            WeatherIcon.Text = "";
            Temperature.Text = "–";
            Description.Text = "Hava durumu alınamadı";
            Range.Text = "";
            StaleText.Text = "";
            ShowForecast(null);
            return;
        }
        WeatherIcon.Text = r.Icon;
        Temperature.Text = $"{Math.Round(r.TemperatureC):0}°";
        Description.Text = r.Description;
        Range.Text = $"En yüksek {Math.Round(r.HighC):0}°  En düşük {Math.Round(r.LowC):0}°";
        StaleText.Text = ok ? "" : "Son güncelleme " + r.FetchedAt.LocalDateTime.ToString(
            r.FetchedAt.LocalDateTime.Date == DateTime.Today ? "HH:mm" : "d MMM HH:mm", Format.Turkish);
        ShowForecast(r);
    }

    private void ShowForecast(WeatherReport? r)
    {
        Details.Text = r is null ? "" : $"Hissedilen {Math.Round(r.FeelsLikeC):0}°  ·  Nem %{r.HumidityPercent}  ·  {Math.Round(r.WindKmh):0} km/sa";
        Hours.Children.Clear();
        Days.Children.Clear();
        if (r is null) return;

        // Üçer saat arayla beş sütun.
        foreach (var h in r.Hours.Where((_, i) => i % 3 == 0).Take(5))
        {
            Hours.Children.Add(new StackPanel
            {
                ToolTip = h.RainPercent is { } rain ? $"Yağış olasılığı %{rain}" : null,
                Children = { Line(h.Time.ToString("HH"), true), Emoji(h.Icon, 17), Line($"{Math.Round(h.TemperatureC):0}°", false) },
            });
        }
        foreach (var d in r.Days.Skip(1).Take(3))
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            foreach (var width in (double[])[1.5, 0.8, 1.1, 1.6]) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            TextBlock[] cells =
            [
                Line(d.Date.ToString("ddd", Format.Turkish), false), Emoji(d.Icon, 14),
                Line(d.RainPercent is { } rain ? $"%{rain}" : "", true), Line($"{Math.Round(d.HighC):0}° / {Math.Round(d.LowC):0}°", false),
            ];
            cells[0].HorizontalAlignment = HorizontalAlignment.Left;
            cells[3].HorizontalAlignment = HorizontalAlignment.Right;
            for (var i = 0; i < cells.Length; i++)
            {
                Grid.SetColumn(cells[i], i);
                row.Children.Add(cells[i]);
            }
            Days.Children.Add(row);
        }
    }

    private static TextBlock Line(string text, bool muted)
    {
        var block = new TextBlock { Text = text, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, muted ? "MutedBrush" : "TextBrush");
        return block;
    }

    private static TextBlock Emoji(string icon, double size)
    {
        var block = Line(icon, false);
        (block.FontFamily, block.FontSize) = (new System.Windows.Media.FontFamily("Segoe UI Emoji"), size);
        return block;
    }

    private void OnChangeCity(object sender, RoutedEventArgs e)
    {
        ShowSearch(true);
        Query.Focus();
    }

    private void OnCancel(object sender, RoutedEventArgs e) => ShowSearch(false);

    private async void OnQueryKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await SearchAsync();
    }

    private async void OnSearch(object sender, RoutedEventArgs e) => await SearchAsync();

    private async Task SearchAsync()
    {
        var query = Query.Text.Trim();
        if (query.Length < 2) return;
        Results.Children.Clear();
        SearchStatus.Text = "Aranıyor…";
        var places = await _client.SearchAsync(query);
        if (query != Query.Text.Trim()) // Bu sırada yazı değişti; eski sonuç gösterilmez.
        {
            SearchStatus.Text = "";
            return;
        }
        SearchStatus.Text = places.Count == 0 ? "Sonuç yok. Yazımı ve bağlantıyı denetle." : "";
        Results.Children.Clear();
        foreach (var place in places)
        {
            var button = new Button
            {
                Style = (Style)FindResource("LinkButton"),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Content = new TextBlock { Text = place.Name, TextTrimming = TextTrimming.CharacterEllipsis },
                ToolTip = place.Name,
            };
            button.Click += async (_, _) => await SelectAsync(place);
            Results.Children.Add(button);
        }
    }

    private async Task SelectAsync(Place place)
    {
        (_settings.City, _settings.Latitude, _settings.Longitude) = (place.Name, place.Latitude, place.Longitude);
        _save();
        _client = _shared = _createClient(); // Önceki şehrin raporu yeni şehir adıyla görünmesin.
        Query.Text = "";
        WeatherIcon.Text = Temperature.Text = Range.Text = StaleText.Text = "";
        ShowForecast(null);
        Description.Text = "Yükleniyor…";
        ShowSearch(false);
        await RefreshAsync();
    }
}
