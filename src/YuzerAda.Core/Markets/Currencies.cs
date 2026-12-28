namespace YuzerAda.Core.Markets;

public sealed record Currency(string Code, string Name);

/// <summary>Widget'ta seçilebilenler. "GRAM" ve "ONS" altındır; diğerleri TCMB'nin kodlarıdır.</summary>
public static class Currencies
{
    public const string Gram = "GRAM";
    public const string Ounce = "ONS";

    public static IReadOnlyList<Currency> All { get; } =
    [
        new("USD", "ABD doları"), new("EUR", "Euro"), new("GBP", "İngiliz sterlini"), new(Gram, "Gram altın"), new(Ounce, "Ons altın"),
        new("CHF", "İsviçre frangı"), new("JPY", "Japon yeni"), new("CAD", "Kanada doları"), new("AUD", "Avustralya doları"), new("SEK", "İsveç kronu"),
        new("NOK", "Norveç kronu"), new("DKK", "Danimarka kronu"), new("SAR", "Suudi riyali"), new("AED", "BAE dirhemi"), new("QAR", "Katar riyali"),
        new("KWD", "Kuveyt dinarı"), new("RUB", "Rus rublesi"), new("CNY", "Çin yuanı"), new("AZN", "Azerbaycan manatı"), new("KZT", "Kazak tengesi"),
        new("RON", "Rumen leyi"), new("KRW", "Güney Kore wonu"), new("PKR", "Pakistan rupisi"),
    ];

    public static IReadOnlyList<string> Defaults { get; } = ["USD", "EUR", "GBP", Gram];

    public static Currency? Find(string code) => All.FirstOrDefault(c => c.Code == code);

    public static bool IsGold(string code) => code is Gram or Ounce;
}
