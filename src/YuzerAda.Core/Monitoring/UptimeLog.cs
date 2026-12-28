using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YuzerAda.Core.Display;

namespace YuzerAda.Core.Monitoring;

/// <summary>Tek bir kesinti. End boşsa sürüyordur.</summary>
public sealed class Outage
{
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset? End { get; set; }
    public string? Reason { get; set; }
}

/// <summary>Bir saatin yoklamaları.</summary>
public sealed record UptimeHour(DateTimeOffset Start, int Ok, int Failed, long TotalMs, long MaxMs);

/// <summary>Bir dönemin özeti. Uptime 0..1'dir; o dönemde hiç yoklama yapılmadıysa null.</summary>
public readonly record struct UptimeSummary(double? Uptime, TimeSpan? Latency, int Outages, TimeSpan Down);

/// <summary>
/// İzlenen adreslerin son 30 günü: saatlik sayılar ve kesintiler. Uygulama kapalıyken geçen süre sayılmaz;
/// ne erişilebilir ne de kesik sayılır, çünkü bilinmez.
/// </summary>
public sealed class UptimeLog
{
    public static readonly TimeSpan Kept = TimeSpan.FromDays(30);
    internal const int MaxOutages = 200;

    /// <summary>Dosyadaki kayıt. Saatler [saat, başarılı, başarısız, toplam ms, en uzun ms] dizileridir; dosya küçük kalır.</summary>
    internal sealed class Record
    {
        public DateTimeOffset LastCheck { get; set; }

        /// <summary>Yoklamalar bu andan beri aralıksız sürüyor; daha öncesi bilinmez.</summary>
        [JsonIgnore] public DateTimeOffset Unbroken { get; set; }

        public List<long[]> Hours { get; set; } = [];
        public List<Outage> Outages { get; set; } = [];
    }

    private readonly Dictionary<string, Record> _records = new(StringComparer.Ordinal);

    /// <summary>Panonun az önce işlediği yoklamayı yazar.</summary>
    /// <param name="longestGap">İki yoklama arasında bundan uzun süre geçtiyse bilgisayar uyumuştur; kesinti o araya uzatılmaz.</param>
    public void Add(MonitorEntry entry, ProbeResult result, DateTimeOffset now, TimeSpan longestGap)
    {
        if (!_records.TryGetValue(entry.Key, out var record)) record = _records[entry.Key] = new Record { LastCheck = now };
        var hour = now.ToUnixTimeSeconds() / 3600;
        if (record.Hours.Count == 0 || record.Hours[^1][0] != hour)
        {
            // Saat geri alındıysa eski sıra bozulmasın diye sonrakiler atılır.
            record.Hours.RemoveAll(h => h[0] >= hour || h[0] < hour - (long)Kept.TotalHours);
            record.Hours.Add([hour, 0, 0, 0, 0]);
        }
        var last = record.Hours[^1];
        if (result.Ok)
        {
            var ms = (long)Math.Round(result.Latency.TotalMilliseconds);
            last[1]++;
            last[3] += ms;
            last[4] = Math.Max(last[4], ms);
        }
        else last[2]++;

        var gapped = now - record.LastCheck > longestGap;
        if (gapped || record.Unbroken == default || record.Unbroken > now) record.Unbroken = now;
        record.Outages.RemoveAll(o => o.End < now - Kept);
        var open = record.Outages.Count > 0 && record.Outages[^1].End is null ? record.Outages[^1] : null;
        if (open is not null && gapped)
        {
            open.End = Later(record.LastCheck, open.Start);
            open = null;
        }
        if (entry.Status == MonitorStatus.Down)
        {
            if (open is null)
            {
                // Uykudan ya da ağsızlıktan önce başlamış kesinti yalnızca sonrası için yazılır.
                record.Outages.Add(new Outage { Start = Later(entry.Since, record.Unbroken), Reason = result.Error });
                if (record.Outages.Count > MaxOutages) record.Outages.RemoveAt(0);
            }
        }
        else if (open is not null && entry.Status == MonitorStatus.Up) open.End = now;
        record.LastCheck = now;
    }

    /// <summary>Artık izlenmeyen adreslerin geçmişini siler.</summary>
    public void Keep(IEnumerable<string> addresses)
    {
        var keys = addresses.Select(EndpointParser.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var key in _records.Keys.Where(k => !keys.Contains(k)).ToList()) _records.Remove(key);
    }

    public UptimeSummary Summary(string address, TimeSpan period, DateTimeOffset now)
    {
        if (Find(address) is not { } record) return default;
        var from = now - period;
        var hours = record.Hours.Where(h => h[0] > from.ToUnixTimeSeconds() / 3600).ToList();
        long ok = hours.Sum(h => h[1]), all = ok + hours.Sum(h => h[2]);
        var outages = record.Outages.Where(o => (o.End ?? now) > from).ToList();
        return new UptimeSummary(all == 0 ? null : (double)ok / all, ok == 0 ? null : TimeSpan.FromMilliseconds((double)hours.Sum(h => h[3]) / ok),
            outages.Count, outages.Aggregate(TimeSpan.Zero, (sum, o) => sum + ((o.End ?? now) - Later(o.Start, from))));
    }

    /// <summary>Eskiden yeniye <paramref name="count"/> dilim; her biri <paramref name="hoursEach"/> saattir. Yoklama yapılmayan dilim sıfırdır.</summary>
    public IReadOnlyList<UptimeHour> Slices(string address, int count, int hoursEach, DateTimeOffset now)
    {
        var end = now.ToUnixTimeSeconds() / 3600 + 1;
        var hours = Find(address)?.Hours ?? [];
        return [.. Enumerable.Range(0, count).Select(i =>
        {
            var first = end - (long)(count - i) * hoursEach;
            var part = hours.Where(h => h[0] >= first && h[0] < first + hoursEach).ToList();
            return new UptimeHour(DateTimeOffset.FromUnixTimeSeconds(first * 3600), (int)part.Sum(h => h[1]), (int)part.Sum(h => h[2]),
                part.Sum(h => h[3]), part.Count == 0 ? 0 : part.Max(h => h[4]));
        })];
    }

    /// <summary>Yeniden eskiye kesintiler.</summary>
    public IReadOnlyList<Outage> Outages(string address) => Find(address) is { } record ? [.. record.Outages.AsEnumerable().Reverse()] : [];

    private Record? Find(string address) => _records.GetValueOrDefault(EndpointParser.Key(address));

    private static DateTimeOffset Later(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

    public string Save() => JsonSerializer.Serialize(_records);

    /// <summary>Kaydedilmiş geçmişi okur. Bozuk dosya boş geçmiştir; açık kalmış kesinti son yoklamada bitmiş sayılır.</summary>
    public static UptimeLog Load(string? json)
    {
        var log = new UptimeLog();
        Dictionary<string, Record?>? saved = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(json)) saved = JsonSerializer.Deserialize<Dictionary<string, Record?>>(json);
        }
        catch (JsonException)
        {
            // Geçmiş yeniden birikir.
        }
        foreach (var (key, record) in saved ?? [])
        {
            if (record is null) continue;
            record.Hours = [.. (record.Hours ?? []).Where(h => h is { Length: 5 } && h.All(v => v >= 0)).DistinctBy(h => h[0]).OrderBy(h => h[0])];
            record.Outages = [.. (record.Outages ?? []).Where(o => o is not null).OrderBy(o => o.Start)];
            foreach (var outage in record.Outages.Where(o => o.End is null)) outage.End = Later(record.LastCheck, outage.Start);
            log._records[key] = record;
        }
        return log;
    }
}

/// <summary>Geçmişin ekrandaki ve rapordaki yazıları.</summary>
public static class UptimeText
{
    /// <summary>"%99,87". Tek bir hata bile varsa %100 yazılmaz: aşağı yuvarlanır.</summary>
    public static string Percent(double? uptime) => uptime is not { } value ? "—"
        : value >= 1 ? "%100"
        : string.Create(Format.Turkish, $"%{Math.Floor(Math.Round(value * 10000, 6)) / 100:0.##}");

    public static string Duration(TimeSpan t) => t.TotalDays >= 1 ? $"{(int)t.TotalDays} gün {t.Hours} sa" : MonitorText.Duration(t);

    /// <summary>"28.12 14:05 · 12 dk · zaman aşımı"</summary>
    public static string Line(Outage o, DateTimeOffset now, TimeZoneInfo zone)
    {
        var start = TimeZoneInfo.ConvertTime(o.Start, zone);
        return string.Create(Format.Turkish, $"{start:dd.MM HH:mm}")
            + " · " + (o.End is { } end ? Duration(end - o.Start) : Duration(now - o.Start) + ", sürüyor")
            + (string.IsNullOrEmpty(o.Reason) ? "" : " · " + o.Reason);
    }

    /// <summary>Tarayıcıda açılan ve yazdırılabilen tek dosyalık rapor.</summary>
    public static string Report(UptimeLog log, IReadOnlyList<(string Name, string Address)> targets, DateTimeOffset now, TimeZoneInfo zone)
    {
        static string E(string text) => WebUtility.HtmlEncode(text);
        var html = new StringBuilder("""
            <!DOCTYPE html>
            <html lang="tr"><head><meta charset="utf-8"><title>Sunucu erişim raporu</title><style>
            body{font:14px "Segoe UI",sans-serif;color:#1a1c21;margin:32px auto;max-width:960px;padding:0 16px}
            h1{font-size:22px;margin:0}h2{font-size:16px;margin:28px 0 6px}p{color:#5b616e;margin:4px 0 16px}
            table{border-collapse:collapse;width:100%}th,td{text-align:left;padding:6px 10px;border-bottom:1px solid #dfe2e8}
            th{color:#5b616e;font-weight:600}td.n,th.n{text-align:right;font-variant-numeric:tabular-nums}.bad{color:#c62828}
            </style></head><body>

            """);
        var at = TimeZoneInfo.ConvertTime(now, zone);
        html.Append(string.Create(Format.Turkish, $"<h1>Sunucu erişim raporu</h1><p>{at:dd MMMM yyyy HH:mm} · yalnızca izlemenin açık olduğu süreyi kapsar</p>\n"));
        html.Append("<table><tr><th>Ad</th><th>Adres</th><th class=n>24 saat</th><th class=n>7 gün</th><th class=n>30 gün</th><th class=n>Ortalama yanıt</th><th class=n>Kesinti</th><th class=n>Toplam süre</th></tr>\n");
        foreach (var (name, address) in targets)
        {
            var month = log.Summary(address, UptimeLog.Kept, now);
            html.Append($"<tr><td>{E(name)}</td><td>{E(address)}</td>");
            foreach (var value in new[] { log.Summary(address, TimeSpan.FromDays(1), now).Uptime, log.Summary(address, TimeSpan.FromDays(7), now).Uptime, month.Uptime })
                html.Append($"<td class=\"n{(value < 0.99 ? " bad" : "")}\">{Percent(value)}</td>");
            html.Append($"<td class=n>{E(month.Latency is { } l ? MonitorText.Latency(l) : "—")}</td><td class=n>{month.Outages.ToString(CultureInfo.InvariantCulture)}</td><td class=n>{(month.Outages == 0 ? "—" : Duration(month.Down))}</td></tr>\n");
        }
        html.Append("</table>\n");
        foreach (var (name, address) in targets)
        {
            var outages = log.Outages(address).Where(o => (o.End ?? now) > now - UptimeLog.Kept).ToList();
            if (outages.Count == 0) continue;
            html.Append($"<h2>{E(name)}: kesintiler</h2><table><tr><th>Başlangıç</th><th>Bitiş</th><th class=n>Süre</th><th>Neden</th></tr>\n");
            foreach (var o in outages)
            {
                var end = o.End is { } done ? TimeZoneInfo.ConvertTime(done, zone).ToString("dd.MM.yyyy HH:mm", Format.Turkish) : "sürüyor";
                html.Append($"<tr><td>{TimeZoneInfo.ConvertTime(o.Start, zone).ToString("dd.MM.yyyy HH:mm", Format.Turkish)}</td><td>{end}</td><td class=n>{Duration((o.End ?? now) - o.Start)}</td><td>{E(o.Reason ?? "")}</td></tr>\n");
            }
            html.Append("</table>\n");
        }
        return html.Append("</body></html>\n").ToString();
    }
}
