using System.Text.Json;

namespace YuzerAda.Core.Weather;

public record WeatherReport(double TemperatureC, double HighC, double LowC, string Description, string Icon,
    DateTimeOffset FetchedAt);

public record Place(string Name, double Latitude, double Longitude);

/// <summary>Ağ veya servis hataları dışarı sızmaz; son başarılı rapor <see cref="Last"/> içinde kalır.</summary>
public sealed class WeatherClient(HttpClient http, TimeProvider time)
{
    public WeatherReport? Last { get; private set; }

    public async Task<bool> RefreshAsync(double lat, double lon, CancellationToken ct = default)
    {
        var url = FormattableString.Invariant(
            $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}") +
            "&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min" +
            "&timezone=auto&forecast_days=1";

        var report = await TryGetAsync(url, root =>
        {
            var current = root.GetProperty("current");
            var daily = root.GetProperty("daily");
            var (text, icon) = WeatherCodes.Describe(current.GetProperty("weather_code").GetInt32());
            return new WeatherReport(
                current.GetProperty("temperature_2m").GetDouble(),
                daily.GetProperty("temperature_2m_max")[0].GetDouble(),
                daily.GetProperty("temperature_2m_min")[0].GetDouble(),
                text, icon, time.GetUtcNow());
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
            or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            return null;
        }
    }
}
