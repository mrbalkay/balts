using System.IO;
using System.Windows;
using YuzerAda.App.Island;
using YuzerAda.App.Services;
using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;

namespace YuzerAda.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var settings = new SettingsStore(Path.Combine(Log.Folder, "settings.json")).Load();
        var timer = new CountdownTimer(TimeProvider.System);
        var state = new IslandState(TimeProvider.System, timer);
        var media = new MediaService();
        var island = new IslandWindow(settings, state, timer, media, new MonitorService());
        media.Changed += info => { state.Media = info; island.Refresh(); };
        island.Show();
        _ = media.StartAsync();
    }
}
