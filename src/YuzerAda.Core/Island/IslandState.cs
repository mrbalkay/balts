namespace YuzerAda.Core.Island;

public enum IslandMode { Clock, Media, Timer, Message, Alert }

public record MediaInfo(string Title, string Artist, bool IsPlaying);

/// <param name="Level">0..1 arası çubuk değeri; yoksa null.</param>
public record IslandAlert(string Icon, string Text, double? Level)
{
    /// <summary>Ses düzeyi gibi kullanıcının kendi yaptığı değil, ona haber verilen bir şey.</summary>
    public bool IsWarning => Icon is "timer" or "lowbattery";
}

/// <param name="AppId">Tıklayınca açılacak uygulama; bilinmiyorsa null.</param>
/// <param name="Dismissed">Kullanıcı mesajı kapatınca çalışır.</param>
/// <param name="Glow">Adanın çevresinde gökkuşağı parlar; kullanıcının kendi işinin onayında parlamaz.</param>
/// <param name="Sticky">Süresi dolmaz, kullanıcı kapatana kadar kalır (hatırlatmalar).</param>
public record IslandMessage(string App, string Title, string Text, string? AppId = null, bool Sticky = false,
    Action? Dismissed = null, bool Glow = true);

/// <summary>Adanın o an neyi göstereceğine karar verir.</summary>
public sealed class IslandState(TimeProvider time, CountdownTimer timer)
{
    public static readonly TimeSpan AlertDuration = TimeSpan.FromMilliseconds(2500);
    public static readonly TimeSpan MessageDuration = TimeSpan.FromSeconds(5);
    private const int MaxMessages = 3;

    private static readonly IslandAlert TimerFinishedAlert = new("timer", "Süre doldu", null);

    private IslandAlert? _alert;
    private long _alertShownAt;
    private readonly Queue<IslandMessage> _messages = new();
    private readonly Queue<IslandMessage> _sticky = new();
    private long _messageShownAt;

    private MediaInfo? _media;
    private bool _mediaFirst;

    public MediaInfo? Media
    {
        get => _media;
        set
        {
            _media = value;
            if (!IsMediaPlaying) _mediaFirst = false;
        }
    }

    /// <summary>Kullanıcı şarkının kapalı adada görünmesini istemiyorsa false.</summary>
    public bool MediaAllowed { get; set; } = true;

    private bool IsMediaPlaying => _media is { IsPlaying: true } media && !string.IsNullOrWhiteSpace(media.Title);

    /// <summary>Geri sayım ile şarkı aynı anda sürüyorsa adanın yanındaki kabarcıkta duran; yoksa null.</summary>
    public IslandMode? Companion => !timer.IsActive || !IsMediaPlaying || !MediaAllowed ? null
        : Mode switch { IslandMode.Timer => IslandMode.Media, IslandMode.Media => IslandMode.Timer, _ => null };

    /// <summary>Adadaki ile kabarcıktaki yer değiştirir.</summary>
    public void Swap() => _mediaFirst = !_mediaFirst;

    private IslandAlert? ShortAlert =>
        _alert is not null && time.GetElapsedTime(_alertShownAt) < AlertDuration ? _alert : null;

    public IslandAlert? CurrentAlert =>
        ShortAlert is { } alert ? alert
        : IsTimerFinished && CurrentMessage is null ? TimerFinishedAlert
        : null;

    /// <summary>Süresi dolan mesajı kuyruktan çıkarıp sıradakine tam süre verir.</summary>
    public IslandMessage? CurrentMessage
    {
        get
        {
            if (_messages.Count > 0 && time.GetElapsedTime(_messageShownAt) >= MessageDuration) DismissMessage();
            return _messages.TryPeek(out var message) || _sticky.TryPeek(out message) ? message : null;
        }
    }

    public IslandMode Mode
    {
        get
        {
            if (!timer.IsActive) _mediaFirst = false; // Sonraki geri sayım yine adada başlasın.
            return Choose();
        }
    }

    private IslandMode Choose() =>
        CurrentAlert is not null ? IslandMode.Alert
        : CurrentMessage is not null ? IslandMode.Message
        : timer.IsActive && !(_mediaFirst && MediaAllowed && IsMediaPlaying) ? IslandMode.Timer
        : IsMediaPlaying ? IslandMode.Media
        : IslandMode.Clock;

    /// <summary>Süreli değildir; kullanıcı uykudan veya tam ekrandan dönünce de görebilsin.</summary>
    public bool IsTimerFinished { get; private set; }

    public void ShowTimerFinished() => IsTimerFinished = true;

    public void DismissTimerFinished() => IsTimerFinished = false;

    public void ShowMessage(IslandMessage message)
    {
        if (message.Sticky)
        {
            _sticky.Enqueue(message);
            return;
        }
        if (CurrentMessage is null or { Sticky: true }) KeepMessage();
        _messages.Enqueue(message);
        if (_messages.Count <= MaxMessages) return;
        _messages.Dequeue();
        KeepMessage();
    }

    /// <summary>Görünen mesajın süresini baştan başlatır.</summary>
    public void KeepMessage() => _messageShownAt = time.GetTimestamp();

    public void DismissMessage()
    {
        if (!_messages.TryDequeue(out _)) _sticky.TryDequeue(out _);
        KeepMessage();
    }

    /// <summary>Uygulamanın bekleyen kalıcı mesajlarını geri çeker; yerine yenisi gelecek ya da haberin konusu kalmadı.</summary>
    public void RemoveSticky(string app)
    {
        var kept = _sticky.Where(m => m.App != app).ToList();
        _sticky.Clear();
        foreach (var message in kept) _sticky.Enqueue(message);
    }

    /// <summary>Hatırlatmalar kalır; yalnızca süreli mesajları siler.</summary>
    public void ClearMessages() => _messages.Clear();

    public void ShowAlert(IslandAlert alert)
    {
        _alert = alert;
        _alertShownAt = time.GetTimestamp();
    }
}
