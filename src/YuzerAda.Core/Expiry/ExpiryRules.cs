using YuzerAda.Core.Display;

namespace YuzerAda.Core.Expiry;

public enum ExpiryKind { Certificate, Domain }

public sealed record ExpiryDate(ExpiryKind Kind, string Name, DateTimeOffset At);

/// <summary>Bir adresin son denetimi. Error, tarih öğrenilemediyse kısa nedendir.</summary>
public sealed record ExpiryResult(DateTimeOffset? Certificate, string? CertificateError, DateTimeOffset? Domain, string? DomainError);

public enum ExpiryLevel { Unknown, Good, Soon, Bad }

public static class ExpiryRules
{
    private const int Expired = -1;
    private static readonly int[] Thresholds = [0, 1, 3, 7, 14, 30];

    /// <summary>Kalan gün; saat değil takvim günü sayılır.</summary>
    private static int Days(DateTimeOffset at, DateTimeOffset now) => (at.ToOffset(now.Offset).Date - now.Date).Days;

    /// <summary>Haber verilecek eşik (30, 14, 7, 3, 1, 0 gün; bittiyse -1); daha varsa null.</summary>
    public static int? Threshold(DateTimeOffset at, DateTimeOffset now)
    {
        if (at <= now) return Expired;
        var days = Days(at, now);
        return days > Thresholds[^1] ? null : Thresholds.First(t => days <= t);
    }

    /// <summary>"45 gün", "yarın bitiyor", "3 gün önce bitti".</summary>
    public static string Left(DateTimeOffset at, DateTimeOffset now) => (at <= now, Days(at, now)) switch
    {
        (true, 0) => "bugün bitti",
        (true, var days) => $"{-days} gün önce bitti",
        (_, 0) => "bugün bitiyor",
        (_, 1) => "yarın bitiyor",
        var (_, days) => $"{days} gün",
    };

    /// <summary>
    /// Yeni bir eşiğe giren süreler. told, söylenmiş eşikleri tutar ve ayarlarda saklanır: uygulama her açılışta aynı haberi vermez,
    /// yenilenen sürenin eski kaydı silinir.
    /// </summary>
    public static IReadOnlyList<(string Title, string Detail)> Announce(IEnumerable<ExpiryDate> dates, Dictionary<string, int> told, DateTimeOffset now)
    {
        List<ExpiryDate> fresh = [];
        foreach (var date in dates)
        {
            var prefix = $"{date.Kind}|{date.Name}|";
            var key = prefix + date.At.ToOffset(now.Offset).ToString("yyyy-MM-dd", Format.Turkish);
            foreach (var old in told.Keys.Where(k => k != key && k.StartsWith(prefix, StringComparison.Ordinal)).ToList()) told.Remove(old);
            if (Threshold(date.At, now) is not { } threshold || (told.TryGetValue(key, out var last) && last <= threshold)) continue;
            told[key] = threshold;
            fresh.Add(date);
        }
        if (fresh.Count == 0) return [];
        if (fresh is not [var one])
            return [($"{fresh.Count} sürenin bitişi yaklaştı ya da geçti", string.Join(", ", fresh.OrderBy(d => d.At).Select(Subject)))];
        var what = one.At <= now ? "sona erdi" : Days(one.At, now) is > 1 and var days ? $"{days} gün sonra bitiyor" : Left(one.At, now);
        return [($"{Subject(one)} {what}", one.At.ToOffset(now.Offset).ToString("d MMMM yyyy", Format.Turkish))];
    }

    /// <summary>"SSL 43 gün · Alan adı 210 gün".</summary>
    public static string Status(ExpiryResult? result, DateTimeOffset now)
    {
        if (result is null) return "Denetleniyor…";
        List<string> parts = [];
        if (result.Certificate is { } certificate) parts.Add("SSL " + Left(certificate, now));
        else if (result.CertificateError is { } why) parts.Add("SSL " + why);
        if (result.Domain is { } domain) parts.Add("Alan adı " + Left(domain, now));
        else if (result.DomainError is { } reason) parts.Add("Alan adı " + reason);
        return string.Join(" · ", parts);
    }

    /// <summary>En yakın bitişe göre renk; tarihi öğrenilemeyen, kırmızı değil belirsiz sayılır.</summary>
    public static ExpiryLevel Level(ExpiryResult? result, DateTimeOffset now)
    {
        DateTimeOffset?[] dates = [result?.Certificate, result?.Domain];
        var known = dates.OfType<DateTimeOffset>().ToList();
        if (known.Count == 0) return ExpiryLevel.Unknown;
        return Threshold(known.Min(), now) switch
        {
            null => result!.CertificateError is null ? ExpiryLevel.Good : ExpiryLevel.Unknown,
            <= 7 => ExpiryLevel.Bad,
            _ => ExpiryLevel.Soon,
        };
    }

    private static string Subject(ExpiryDate date) => date.Name + (date.Kind == ExpiryKind.Certificate ? " sertifikası" : " alan adı");
}
