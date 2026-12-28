using YuzerAda.Core.Display;

namespace YuzerAda.Core.Monitoring;

/// <summary>İzleme satırlarında ve duyurularda görünen kısa yazılar.</summary>
public static class MonitorText
{
    /// <summary>
    /// Bir turda biriken değişimlerin duyuruları. Ağ kesilince hepsi birden düşer; ada birkaç mesajdan
    /// fazlasını sıraya almadığı için aynı yöndeki değişimler tek duyuruda toplanır.
    /// </summary>
    public static IReadOnlyList<(string Title, string Detail)> Announce(IReadOnlyList<MonitorEvent> events) =>
        [.. events.GroupBy(e => e.IsDown).OrderByDescending(g => g.Key).Select(g => g.Count() == 1
            ? (g.First().Title, g.First().Detail)
            : ($"{g.Count()} adres {(g.Key ? "yanıt vermiyor" : "yeniden erişilebilir")}",
                string.Join(", ", g.Select(e => string.IsNullOrWhiteSpace(e.Target.Name) ? e.Target.Address : e.Target.Name))))];

    /// <summary>"&lt;1 ms", "12 ms", bir saniyeden itibaren "1,2 sn".</summary>
    public static string Latency(TimeSpan t)
    {
        var ms = Math.Round(t.TotalMilliseconds, MidpointRounding.AwayFromZero);
        return t.TotalMilliseconds < 1 ? "<1 ms"
            : ms < 1000 ? string.Create(Format.Turkish, $"{ms:0} ms")
            : string.Create(Format.Turkish, $"{t.TotalSeconds:0.0} sn");
    }

    /// <summary>Satırın alt yazısı; kapalıysa ne zamandır kapalı olduğunu ve nedenini söyler.</summary>
    public static string Status(MonitorEntry e, DateTimeOffset now) => e.Status switch
    {
        MonitorStatus.Up => $"Erişilebilir · {Latency(e.Latency.GetValueOrDefault())}",
        MonitorStatus.Down => $"Yanıt vermiyor · {Duration(now - e.Since)}" + (e.Error is null ? "" : $" · {e.Error}"),
        _ => "Denetleniyor…",
    };

    /// <summary>"45 sn", "4 dk", "2 sa 5 dk"; aşağı yuvarlar.</summary>
    internal static string Duration(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalMinutes < 1 ? $"{t.Seconds} sn"
            : t.TotalHours < 1 ? $"{t.Minutes} dk"
            : $"{(int)t.TotalHours} sa {t.Minutes} dk";
    }
}
