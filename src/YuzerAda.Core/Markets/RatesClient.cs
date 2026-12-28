using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using YuzerAda.Core.Display;

namespace YuzerAda.Core.Markets;

/// <summary>TCMB'nin bir günlük kur listesi. Selling: bir birimin döviz satış fiyatı, TL.</summary>
public sealed record Bulletin(DateOnly Date, IReadOnlyDictionary<string, decimal> Selling);

/// <param name="Change">Önceki iş gününe göre oran; bilinmiyorsa null.</param>
public sealed record Quote(string Code, string Name, string Price, decimal? Change);

/// <param name="OunceAt">Altının okunduğu an; döviz listesinin kendi tarihi vardır.</param>
public sealed record Rates(Bulletin Bulletin, Bulletin? Previous, decimal? OunceUsd, DateTimeOffset? OunceAt)
{
    private const decimal GramsPerOunce = 31.1034768m;

    public IReadOnlyList<Quote> Quotes(IEnumerable<string> codes) =>
        [.. codes.Select(Currencies.Find).OfType<Currency>().Select(c => new Quote(c.Code, c.Name, Price(c.Code), Change(c.Code)))];

    private string Price(string code) => code switch
    {
        Currencies.Ounce => OunceUsd is { } ounce ? ounce.ToString("N2", Format.Turkish) + " $" : "–",
        Currencies.Gram => OunceUsd is { } ounce && Bulletin.Selling.TryGetValue("USD", out var usd)
            ? (ounce * usd / GramsPerOunce).ToString("N2", Format.Turkish) + " ₺" : "–",
        _ => Bulletin.Selling.TryGetValue(code, out var price) ? price.ToString("N4", Format.Turkish) + " ₺" : "–",
    };

    private decimal? Change(string code) =>
        Bulletin.Selling.TryGetValue(code, out var now) && Previous is not null && Previous.Selling.TryGetValue(code, out var before) && before > 0 ? now / before - 1 : null;
}

/// <summary>Kurları TCMB'den, altının ons fiyatını gold-api.com'dan okur. Hatalar dışarı sızmaz; son başarılı okuma <see cref="Last"/> içinde kalır.</summary>
public sealed class RatesClient(HttpClient http, TimeProvider time)
{
    private const string Root = "https://www.tcmb.gov.tr/kurlar/";
    private const string Gold = "https://api.gold-api.com/price/XAU";
    private const int LongestHoliday = 12; // Bayram tatili hafta sonuyla birleşince bile önceki liste bulunur.

    public Rates? Last { get; private set; }

    /// <summary>Son denemede istenenlerin hepsi okunduysa true.</summary>
    public async Task<bool> RefreshAsync(bool gold, CancellationToken ct = default)
    {
        var bulletinTask = BulletinAsync(Root + "today.xml", ct);
        var ounceTask = gold ? OunceAsync(ct) : Task.FromResult<decimal?>(null);
        var (bulletin, ounce) = ((await bulletinTask).Value, await ounceTask);
        if ((bulletin ?? Last?.Bulletin) is not { } current) return false;
        // Yeni liste günde bir kez çıkar; önceki gün yalnızca o zaman aranır.
        var previous = Last is { Previous: not null } last && last.Bulletin.Date == current.Date ? last.Previous : await PreviousAsync(current.Date, ct);
        Last = new Rates(current, previous, ounce ?? Last?.OunceUsd, ounce is null ? Last?.OunceAt : time.GetUtcNow());
        return bulletin is not null && (!gold || ounce is not null);
    }

    /// <summary>Hafta sonu ve tatilde liste yayımlanmaz; bulunana kadar bir gün geri gidilir.</summary>
    private async Task<Bulletin?> PreviousAsync(DateOnly date, CancellationToken ct)
    {
        for (var back = 1; back <= LongestHoliday; back++)
        {
            var day = date.AddDays(-back);
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            var url = Root + day.ToString("yyyyMM'/'ddMMyyyy", CultureInfo.InvariantCulture) + ".xml";
            var (found, isMissing) = await BulletinAsync(url, ct);
            // Geçici hata tatil sayılmaz: bir önceki günle karşılaştırmak yanlış yüzde gösterirdi. Sonraki yenilemede yeniden denenir.
            if (!isMissing) return found is not null && found.Date < date ? found : null;
        }
        return null;
    }

    private Task<(Bulletin? Value, bool IsMissing)> BulletinAsync(string url, CancellationToken ct) => TryAsync(url, stream =>
    {
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 1_000_000 });
        return Parse(XDocument.Load(reader));
    }, ct);

    private async Task<decimal?> OunceAsync(CancellationToken ct) => (await TryAsync(Gold, stream =>
    {
        using var json = JsonDocument.Parse(stream);
        var price = json.RootElement.GetProperty("price").GetDecimal();
        return price > 0 ? new Bulletin(default, new Dictionary<string, decimal> { [Currencies.Ounce] = price }) : null;
    }, ct)).Value?.Selling[Currencies.Ounce];

    public static Bulletin? Parse(XDocument document)
    {
        if (document.Root is not { } root || !DateOnly.TryParseExact((string?)root.Attribute("Tarih"), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return null;
        Dictionary<string, decimal> selling = [];
        foreach (var e in root.Elements("Currency"))
        {
            // Bazı satırların fiyatı boştur (XDR gibi); Japon yeni 100 birim üzerinden yazılır.
            if ((string?)e.Attribute("CurrencyCode") is not { Length: > 0 } code || Number(e, "ForexSelling") is not { } price || price <= 0) continue;
            selling[code] = price / (Number(e, "Unit") is { } unit and > 0 ? unit : 1);
        }
        return selling.Count > 0 ? new Bulletin(date, selling) : null;
    }

    private static decimal? Number(XElement e, string name) =>
        decimal.TryParse(((string?)e.Element(name))?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;

    /// <summary>IsMissing: sunucu yanıt verdi, sayfa yok (404).</summary>
    private async Task<(Bulletin? Value, bool IsMissing)> TryAsync(string url, Func<Stream, Bulletin?> parse, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return (null, response.StatusCode == HttpStatusCode.NotFound);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return (parse(stream), false);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or XmlException
            or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return (null, false);
        }
    }
}
