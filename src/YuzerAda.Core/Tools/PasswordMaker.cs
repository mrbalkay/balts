using System.Security.Cryptography;

namespace YuzerAda.Core.Tools;

/// <summary>Parola üreticinin seçenekleri. Üretilen parola hiçbir yere kaydedilmez.</summary>
public sealed class PasswordOptions
{
    public const int MinLength = 6;
    public const int MaxLength = 64;

    public int Length { get; set; } = 16;
    public bool Upper { get; set; } = true;
    public bool Digits { get; set; } = true;
    public bool Symbols { get; set; } = true;

    internal void Normalize() => Length = Math.Clamp(Length, MinLength, MaxLength);
}

public static class PasswordMaker
{
    // Birbirine benzeyenler (l, I, 1, O, 0, o) yoktur: parola telefonda okunabilir, kâğıttan yazılabilir.
    private const string Lower = "abcdefghijkmnpqrstuvwxyz";
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Digits = "23456789";
    // Komut satırında ve bağlantı metinlerinde sorun çıkaran tırnak, ters bölü, boşluk, &, <, > ve ; yoktur.
    private const string Symbols = "!@#$%*-_=+?";

    /// <summary>Seçilen her türden en az bir karakter içerir.</summary>
    public static string Create(PasswordOptions options)
    {
        var sets = Sets(options);
        var all = string.Concat(sets);
        var length = Math.Clamp(options.Length, PasswordOptions.MinLength, PasswordOptions.MaxLength);
        var result = new char[length];
        for (var i = 0; i < length; i++)
        {
            var set = i < sets.Count ? sets[i] : all;
            result[i] = set[RandomNumberGenerator.GetInt32(set.Length)];
        }
        RandomNumberGenerator.Shuffle<char>(result);
        return new string(result);
    }

    public static string Strength(PasswordOptions options)
    {
        var bits = Math.Clamp(options.Length, PasswordOptions.MinLength, PasswordOptions.MaxLength) * Math.Log2(Sets(options).Sum(s => s.Length));
        return bits < 50 ? "zayıf" : bits < 75 ? "orta" : bits < 100 ? "güçlü" : "çok güçlü";
    }

    private static List<string> Sets(PasswordOptions o) =>
        [Lower, .. o.Upper ? [Upper] : (string[])[], .. o.Digits ? [Digits] : (string[])[], .. o.Symbols ? [Symbols] : (string[])[]];
}
