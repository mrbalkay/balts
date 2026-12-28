using YuzerAda.App.Services;
using YuzerAda.App.Widgets;
using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>Ada sekmelerinin kullandığı ortak servisler.</summary>
public sealed record IslandContext(AppSettings Settings, Action Save, IslandState State, CountdownTimer Timer, Pomodoro Pomodoro,
    MediaService Media, VolumeService Volume, NotificationService Notifications, ClipboardService Clipboard, WidgetManager Widgets);

public interface IIslandTab
{
    /// <summary>Sekme görünürken saniyede birkaç kez çağrılır.</summary>
    void Refresh();
}
