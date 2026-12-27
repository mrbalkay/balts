using System.Globalization;
using System.Net;
using Microsoft.Extensions.Time.Testing;
using YuzerAda.Core.Weather;

namespace YuzerAda.Core.Tests;

public class WeatherClientTests
{
    private const string Forecast = """
        {"latitude":41.0,"current":{"time":"2026-12-27T12:00","temperature_2m":8.4,"weather_code":61,
           "apparent_temperature":6.2,"relative_humidity_2m":81,"wind_speed_10m":14.3},
         "hourly":{"time":["2026-12-27T12:00","2026-12-27T13:00"],"temperature_2m":[8.4,9.0],
           "weather_code":[61,3],"precipitation_probability":[70,null]},
         "daily":{"time":["2026-12-27","2026-12-28"],"weather_code":[61,0],
           "temperature_2m_max":[11.2,12.5],"temperature_2m_min":[5.1,4.0],"precipitation_probability_max":[80,5]}}
        """;

    private sealed class StubHandler : HttpMessageHandler
    {
        public Func<HttpResponseMessage> Respond { get; set; } = () => Json(Forecast);
        public string? LastUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastUrl = request.RequestUri!.AbsoluteUri;
            return Task.FromResult(Respond());
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body) };

    private readonly StubHandler _handler = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.Zero));
    private readonly WeatherClient _client;

    public WeatherClientTests() => _client = new WeatherClient(new HttpClient(_handler), _time);

    [Fact]
    public async Task Refresh_ParsesReport()
    {
        Assert.True(await _client.RefreshAsync(41.01, 28.97));
        var r = _client.Last!;
        Assert.Equal((8.4, 11.2, 5.1, "Hafif yağmur", "🌧", _time.GetUtcNow()),
            (r.TemperatureC, r.HighC, r.LowC, r.Description, r.Icon, r.FetchedAt));
        Assert.Equal((6.2, 81, 14.3), (r.FeelsLikeC, r.HumidityPercent, r.WindKmh));
        Assert.Equal([new HourForecast(new DateTime(2026, 12, 27, 12, 0, 0), 8.4, "🌧", 70),
            new HourForecast(new DateTime(2026, 12, 27, 13, 0, 0), 9, "☁", null)], r.Hours);
        Assert.Equal(new DayForecast(new DateOnly(2026, 12, 28), 12.5, 4, "☀", 5), r.Days[1]);
    }

    [Fact]
    public async Task Refresh_UsesDotDecimals_UnderTrCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try { await _client.RefreshAsync(41.01, 28.97); }
        finally { CultureInfo.CurrentCulture = previous; }

        Assert.StartsWith("https://api.open-meteo.com/v1/forecast?latitude=41.01&longitude=28.97&", _handler.LastUrl);
    }

    public static TheoryData<string> Failures => ["500", "429", "network", "timeout", "notjson", "missing", "emptydaily"];

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Refresh_ServerError_KeepsLast(string failure)
    {
        await _client.RefreshAsync(41, 29);
        var before = _client.Last;
        _handler.Respond = () => failure switch
        {
            "500" => Json("", HttpStatusCode.InternalServerError),
            "429" => Json("{\"error\":true}", HttpStatusCode.TooManyRequests),
            "network" => throw new HttpRequestException("yok"),
            "timeout" => throw new TaskCanceledException("zaman aşımı"),
            "notjson" => Json("<html>"),
            "missing" => Json("{\"current\":{}}"),
            _ => Json(Forecast.Replace("[11.2,12.5]", "[]")),
        };

        Assert.False(await _client.RefreshAsync(41, 29));
        Assert.NotNull(before);
        Assert.Same(before, _client.Last);
    }

    [Fact]
    public async Task Search_EscapesTurkishCity()
    {
        _handler.Respond = () => Json("""
            {"results":[{"name":"Şanlıurfa","latitude":37.16,"longitude":38.79,"admin1":"Şanlıurfa","country":"Türkiye"},
                        {"name":"Urfa","latitude":1,"longitude":2}]}
            """);

        var places = await _client.SearchAsync("Şanlıurfa");

        Assert.Equal([new Place("Şanlıurfa, Türkiye", 37.16, 38.79), new Place("Urfa", 1, 2)], places);
        Assert.Contains("name=%C5%9Eanl%C4%B1urfa&count=5&language=tr", _handler.LastUrl);
    }

    [Fact]
    public async Task Search_NoResults_ReturnsEmpty()
    {
        _handler.Respond = () => Json("{\"generationtime_ms\":0.5}");
        Assert.Empty(await _client.SearchAsync("zzzz"));
    }

    [Fact]
    public async Task Search_NetworkError_ReturnsEmpty()
    {
        _handler.Respond = () => throw new HttpRequestException("yok");
        Assert.Empty(await _client.SearchAsync("İzmir"));
    }

    [Theory]
    [InlineData(0, "Açık")]
    [InlineData(61, "Hafif yağmur")]
    [InlineData(95, "Gök gürültülü fırtına")]
    [InlineData(999, "Bilinmiyor")]
    public void Describe_KnownAndUnknown(int code, string expected) =>
        Assert.Equal(expected, WeatherCodes.Describe(code).Text);
}
