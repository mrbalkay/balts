using System.Globalization;
using System.Text.Json;

namespace YuzerAda.Core.Weather;

public record WeatherReport(double TemperatureC, double HighC, double LowC, string Description, string Icon,
    DateTimeOffset FetchedAt, double FeelsLikeC, int HumidityPercent, double WindKmh,
    IReadOnlyList<HourForecast> Hours, IReadOnlyList<DayForecast> Days);

public record HourForecast(DateTime Time, double TemperatureC, string Icon, int? RainPercent);

public record DayForecast(DateOnly Date, double HighC, double LowC, string Icon, int? RainPercent);

public record Place(string Name, double Latitude, double Longitude);

/// <summary>Ağ veya servis hataları dışarı sızmaz; son başarılı rapor <see cref="Last"/> içinde kalır.</summary>
public sealed class WeatherClient(HttpClient http, TimeProvider time)
{
    public WeatherReport? Last { get; private set; }

    public async Task<bool> RefreshAsync(double lat, double lon, CancellationToken ct = default)
    {
        var url = FormattableString.Invariant(
            $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}") +
            "&current=temperature_2m,weather_code,apparent_temperature,relative_humidity_2m,wind_speed_10m" +
            "&hourly=temperature_2m,weather_code,precipitation_probability&forecast_hours=16" +
            "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max" +
            "&timezone=auto&forecast_days=4";

        var report = await TryGetAsync(url, root =>
        {
            var current = root.GetProperty("current");
            var daily = root.GetProperty("daily");
            var (text, icon) = WeatherCodes.Describe(current.GetProperty("weather_code").GetInt32());
            var days = Days(daily);
            return new WeatherReport(
                current.GetProperty("temperature_2m").GetDouble(), days[0].HighC, days[0].LowC, text, icon, time.GetUtcNow(),
                current.GetProperty("apparent_temperature").GetDouble(),
                (int)Math.Round(current.GetProperty("relative_humidity_2m").GetDouble()),
                current.GetProperty("wind_speed_10m").GetDouble(),
                Hours(root.GetProperty("hourly")), days);
        }, ct);

        if (report is null) return false;
        Last = report;
        return true;
    }

    public async Task<IReadOnlyList<Place>> SearchAsync(string city, CancellationToken ct = default)
    {
        var url = "https://geocoding-api.open-meteo.com/v1/search?name=" +
            Uri.EscapeDataString(city.Trim()) + "&count=5&language=tr";

        return await TryGetAsync(url, root =>
        {
            List<Place> places = [];
            if (!root.TryGetProperty("results", out var results)) return places;
            foreach (var r in results.EnumerateArray())
            {
                string?[] parts = [Text(r, "name"), Text(r, "admin1"), Text(r, "country")];
                var name = string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct());
                places.Add(new Place(name, r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble()));
            }
            return places;
        }, ct) ?? [];
    }

    private static List<HourForecast> Hours(JsonElement hourly) =>
        [.. hourly.GetProperty("time").EnumerateArray().Select((t, i) => new HourForecast(
            DateTime.Parse(t.GetString()!, CultureInfo.InvariantCulture),
            hourly.GetProperty("temperature_2m")[i].GetDouble(), Icon(hourly, i), Percent(hourly, "precipitation_probability", i)))];

    private static List<DayForecast> Days(JsonElement daily) =>
        [.. daily.GetProperty("time").EnumerateArray().Select((t, i) => new DayForecast(
            DateOnly.Parse(t.GetString()!, CultureInfo.InvariantCulture),
            daily.GetProperty("temperature_2m_max")[i].GetDouble(), daily.GetProperty("temperature_2m_min")[i].GetDouble(),
            Icon(daily, i), Percent(daily, "precipitation_probability_max", i)))];

    private static string Icon(JsonElement series, int i) =>
        WeatherCodes.Describe(series.GetProperty("weather_code")[i].GetInt32()).Icon;

    private static int? Percent(JsonElement series, string name, int i) =>
        series.GetProperty(name)[i] is { ValueKind: JsonValueKind.Number } v ? (int)Math.Round(v.GetDouble()) : null;

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.GetString() : null;

    private async Task<T?> TryGetAsync<T>(string url, Func<JsonElement, T> parse, CancellationToken ct) where T : class
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return parse(json.RootElement);
        }
        // Son üçü: beklenmeyen JSON biçimi (eksik alan, yanlış tür, boş dizi).
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException
            or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException
            or ArgumentOutOfRangeException or FormatException)
        {
            return null;
        }
    }
}
