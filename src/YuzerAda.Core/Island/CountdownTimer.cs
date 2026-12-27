namespace YuzerAda.Core.Island;

/// <summary>Bitiş anını duvar saatiyle saklar; böylece uyku süresi de sayılır.</summary>
public sealed class CountdownTimer(TimeProvider time)
{
    private DateTimeOffset? _endsAt;
    private TimeSpan? _pausedRemaining;

    public bool IsActive => _endsAt is not null || _pausedRemaining is not null;

    public bool IsPaused => _pausedRemaining is not null;

    public TimeSpan Remaining
    {
        get
        {
            if (_pausedRemaining is { } paused) return paused;
            if (_endsAt is not { } end) return TimeSpan.Zero;
            var left = end - time.GetUtcNow();
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public void Start(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);
        _pausedRemaining = null;
        _endsAt = time.GetUtcNow() + duration;
    }

    public void Pause()
    {
        if (_endsAt is null || Remaining == TimeSpan.Zero) return;
        _pausedRemaining = Remaining;
        _endsAt = null;
    }

    public void Resume()
    {
        if (_pausedRemaining is { } left) Start(left);
    }

    public void Add(TimeSpan extra)
    {
        if (_pausedRemaining is { } left) _pausedRemaining = left + extra;
        else if (_endsAt is { } end) _endsAt = end + extra;
    }

    public void Cancel()
    {
        _endsAt = null;
        _pausedRemaining = null;
    }

    /// <summary>Süre dolduysa zamanlayıcıyı kapatır ve yalnızca bir kez true döner.</summary>
    public bool TryConsumeFinished()
    {
        if (_endsAt is null || Remaining > TimeSpan.Zero) return false;
        Cancel();
        return true;
    }
}
