using YuzerAda.Core.Monitoring;

namespace YuzerAda.Core.Windows;

/// <summary>Changing: başlıyor ya da duruyor. Missing: Windows'ta böyle bir hizmet yok.</summary>
public enum ServiceState { Running, Stopped, Paused, Changing, Missing }

/// <param name="Name">Kısa ad ("Spooler").</param>
/// <param name="Title">Hizmetler penceresinde görünen ad.</param>
public sealed record ServiceReading(string Name, string Title, ServiceState State);

public sealed record ServiceEvent(bool IsDown, string Title, string Detail);

/// <param name="Since">Durumun değiştiği an; ilk okumadan beri aynıysa null.</param>
public sealed record ServiceEntry(string Name, string Title, ServiceState State, DateTimeOffset? Since)
{
    public bool IsDown => State is ServiceState.Stopped or ServiceState.Paused or ServiceState.Missing;
}

/// <summary>İzlenen Windows hizmetlerinin durumu. İlk okuma başlangıç sayılır, duyurulmaz.</summary>
public sealed class ServiceBoard(TimeProvider time)
{
    private List<ServiceEntry> _entries = [];

    public IReadOnlyList<ServiceEntry> Entries => _entries;

    public int DownCount => _entries.Count(e => e.IsDown);

    public IReadOnlyList<ServiceEvent> Update(IReadOnlyList<ServiceReading> readings)
    {
        var now = time.GetUtcNow();
        List<ServiceEvent> events = [];
        List<ServiceEntry> entries = [];
        foreach (var r in readings)
        {
            var old = _entries.Find(e => string.Equals(e.Name, r.Name, StringComparison.OrdinalIgnoreCase));
            // Geçiş kısa sürer; bitince asıl durum görülür.
            var state = r.State == ServiceState.Changing && old is not null ? old.State : r.State;
            var entry = new ServiceEntry(r.Name, r.Title, state, old is null || old.State == state ? old?.Since : now);
            entries.Add(entry);
            if (old is null || old.IsDown == entry.IsDown) continue;
            events.Add(entry.IsDown
                ? new ServiceEvent(true, entry.Title + state switch { ServiceState.Missing => " kaldırılmış", ServiceState.Paused => " duraklatıldı", _ => " durdu" }, "Windows hizmeti")
                : new ServiceEvent(false, $"{entry.Title} yeniden çalışıyor", old.Since is { } since ? $"{MonitorText.Duration(now - since)} durmuştu" : "Windows hizmeti"));
        }
        _entries = entries;
        return events;
    }

    /// <summary>"Çalışıyor", "Durdu · 12 dk".</summary>
    public static string Status(ServiceEntry entry, DateTimeOffset now)
    {
        var text = entry.State switch
        {
            ServiceState.Running => "Çalışıyor",
            ServiceState.Paused => "Duraklatıldı",
            ServiceState.Missing => "Bulunamadı",
            ServiceState.Changing => "Geçişte…",
            _ => "Durdu",
        };
        return entry.IsDown && entry.Since is { } since ? $"{text} · {MonitorText.Duration(now - since)}" : text;
    }
}
