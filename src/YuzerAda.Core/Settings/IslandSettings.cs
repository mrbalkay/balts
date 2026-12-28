using YuzerAda.Core.Island;

namespace YuzerAda.Core.Settings;

public sealed class IslandSettings
{
    /// <summary>Çalışma alanının oranı; başlangıçta üst orta. Bkz. IslandPlacement.</summary>
    public double X { get; set; } = 0.5;
    public double Y { get; set; }
    public AutoHideMode AutoHide { get; set; } = AutoHideMode.Never;
    public bool ShowDate { get; set; }
    public bool Hotkey { get; set; }
    public bool TimerMelody { get; set; } = true;
    public bool CapsLockAlert { get; set; } = true;
    public bool ClipboardHistory { get; set; } = true;
}
