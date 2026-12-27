namespace YuzerAda.Core.Island;

public enum IslandMode { Clock, Media, Timer, Alert }

public record MediaInfo(string Title, string Artist, bool IsPlaying);

/// <param name="Level">0..1 arası çubuk değeri; yoksa null.</param>
public record IslandAlert(string Icon, string Text, double? Level);

/// <summary>Adanın o an neyi göstereceğine karar verir.</summary>
public sealed class IslandState(TimeProvider time, CountdownTimer timer)
{
    public static readonly TimeSpan AlertDuration = TimeSpan.FromMilliseconds(2500);

    private IslandAlert? _alert;
    private long _alertShownAt;

    public MediaInfo? Media { get; set; }

    public IslandAlert? CurrentAlert =>
        _alert is not null && time.GetElapsedTime(_alertShownAt) < AlertDuration ? _alert : null;

    public IslandMode Mode =>
        CurrentAlert is not null ? IslandMode.Alert
        : timer.IsActive ? IslandMode.Timer
        : Media is { IsPlaying: true } media && !string.IsNullOrWhiteSpace(media.Title) ? IslandMode.Media
        : IslandMode.Clock;

    public void ShowAlert(IslandAlert alert)
    {
        _alert = alert;
        _alertShownAt = time.GetTimestamp();
    }
}
