namespace YuzerAda.Core.Island;

/// <summary>Şarj değişimini ve düşük pil eşiklerini uyarıya çevirir; her eşik şarja kadar bir kez uyarır.</summary>
public sealed class PowerAlertTracker
{
    private static readonly int[] Thresholds = [20, 10];

    private bool? _onAc;
    private int _lowestAlerted = int.MaxValue;

    public IslandAlert? Update(bool onAc, int? percent)
    {
        double? level = percent / 100.0;
        var previous = _onAc;
        _onAc = onAc;

        if (onAc) _lowestAlerted = int.MaxValue;
        var crossed = !onAc && percent is { } p ? Thresholds.Where(t => p <= t).DefaultIfEmpty(int.MaxValue).Min() : int.MaxValue;
        var isNewLow = crossed < _lowestAlerted;
        if (isNewLow) _lowestAlerted = crossed;

        if (previous is null) return null;
        if (previous != onAc)
            return onAc ? new IslandAlert("charging", "Şarj oluyor", level) : new IslandAlert("battery", "Pilde", level);
        return isNewLow ? new IslandAlert("lowbattery", $"Pil %{percent}", level) : null;
    }
}
