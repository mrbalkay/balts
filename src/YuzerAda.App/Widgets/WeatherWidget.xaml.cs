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
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(5);

    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Func<WeatherClient> _createClient;
    private readonly DispatcherTimer _timer = new() { Interval = Normal };
    private WeatherClient _client;

    public WeatherWidget(AppSettings settings, Action save, Func<WeatherClient> createClient)
    {
        (_settings, _save, _createClient, _client) = (settings, save, createClient, createClient());
        InitializeComponent();
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) =>
        {
            _timer.Start();
            await RefreshAsync();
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

        if (client.Last is not { } r)
        {
            WeatherIcon.Text = "";
            Temperature.Text = "–";
            Description.Text = "Hava durumu alınamadı";
            Range.Text = "";
            StaleText.Text = "";
            return;
        }
        WeatherIcon.Text = r.Icon;
        Temperature.Text = $"{Math.Round(r.TemperatureC):0}°";
        Description.Text = r.Description;
        Range.Text = $"En yüksek {Math.Round(r.HighC):0}°  En düşük {Math.Round(r.LowC):0}°";
        StaleText.Text = ok ? "" : "Son güncelleme " + r.FetchedAt.LocalDateTime.ToString("HH:mm", Format.Turkish);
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
        if (query != Query.Text.Trim()) return; // Bu sırada yeni bir arama yazıldı.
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
        _client = _createClient(); // Önceki şehrin raporu yeni şehir adıyla görünmesin.
        Query.Text = "";
        WeatherIcon.Text = Temperature.Text = Range.Text = StaleText.Text = "";
        Description.Text = "Yükleniyor…";
        ShowSearch(false);
        await RefreshAsync();
    }
}
