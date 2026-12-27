namespace YuzerAda.Core.Weather;

/// <summary>Open-Meteo'nun kullandığı WMO hava kodları.</summary>
public static class WeatherCodes
{
    public static (string Text, string Icon) Describe(int wmoCode) => wmoCode switch
    {
        0 => ("Açık", "☀"),
        1 => ("Çoğunlukla açık", "🌤"),
        2 => ("Parçalı bulutlu", "⛅"),
        3 => ("Kapalı", "☁"),
        45 or 48 => ("Sisli", "🌫"),
        51 or 53 or 55 => ("Çisenti", "🌦"),
        56 or 57 => ("Dondurucu çisenti", "🌧"),
        61 => ("Hafif yağmur", "🌧"),
        63 => ("Yağmurlu", "🌧"),
        65 => ("Kuvvetli yağmur", "🌧"),
        66 or 67 => ("Dondurucu yağmur", "🌧"),
        71 => ("Hafif kar", "🌨"),
        73 or 77 => ("Karlı", "🌨"),
        75 => ("Yoğun kar", "❄"),
        80 or 81 or 82 => ("Sağanak yağmur", "🌧"),
        85 or 86 => ("Kar sağanağı", "🌨"),
        95 => ("Gök gürültülü fırtına", "⛈"),
        96 or 99 => ("Dolulu fırtına", "⛈"),
        _ => ("Bilinmiyor", "🌡"),
    };
}
