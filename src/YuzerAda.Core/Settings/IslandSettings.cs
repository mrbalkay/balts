using YuzerAda.Core.Island;

namespace YuzerAda.Core.Settings;

public sealed class IslandSettings
{
    /// <summary>Çalışma alanının oranı; başlangıçta üst orta. Bkz. IslandPlacement.</summary>
    public double X { get; set; } = 0.5;
    public double Y { get; set; }
    public AutoHideMode AutoHide { get; set; } = AutoHideMode.Never;
    public bool ShowDate { get; set; }
    /// <summary>Eski sürümlerin "Ctrl+Shift+Boşluk ile aç" seçeneği; açılışta kısayol listesine taşınır.</summary>
    public bool Hotkey { get; set; }
    /// <summary>Pomodoro döngüsünün dakikaları.</summary>
    public int PomodoroWork { get; set; } = 25;
    public int PomodoroBreak { get; set; } = 5;
    public bool TimerMelody { get; set; } = true;
    public bool CapsLockAlert { get; set; } = true;
    public bool ClipboardHistory { get; set; } = true;
}
