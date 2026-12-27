namespace YuzerAda.Core.Island;

public enum AutoHideMode { Never, WhenMaximized, Always }

public static class AutoHide
{
    /// <summary>Fare ayrıldıktan veya olay bittikten sonra bu kadar bekler; ada göz kırpar gibi kaybolmasın.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    /// <param name="isActive">Uyarı, mesaj, açık görünüm veya fare üzerinde.</param>
    public static bool ShouldHide(AutoHideMode mode, bool isMaximizedBelow, bool isActive, TimeSpan idle) =>
        !isActive && idle >= Delay &&
        (mode == AutoHideMode.Always || (mode == AutoHideMode.WhenMaximized && isMaximizedBelow));
}
