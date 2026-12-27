using System.Runtime.InteropServices;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using Windows.Media.Control;

static class Program
{
    [DllImport("user32.dll")] static extern short GetKeyState(int k);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    const string PS = @"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe";
    static async Task Main(string[] a)
    {
        var l = UserNotificationListener.Current;
        Try("status", () => l.GetAccessStatus());
        if (a.Length == 0) return;
        const string gen = "<toast><visual><binding template='ToastGeneric'><text>Generic</text><text>govde</text></binding></visual></toast>";
        Send("eski-sablon", PS, "<toast><visual><binding template='ToastText02'><text id='1'>Eski Gonderen</text><text id='2'>Eski Konu</text></binding></visual></toast>");
        Send("kayitli-aumid", "Test.Kayitli", gen);
        Send("kayitsiz-aumid", "Test.Kayitsiz", gen);
        Send("bastirilmis", PS, gen, t => t.SuppressPopup = true);
        await Task.Delay(1500);
        foreach (var n in await l.GetNotificationsAsync(NotificationKinds.Toast))
        {
            Console.WriteLine($"#{n.Id}");
            Try("  AppInfo null", () => n.AppInfo is null);
            Try("  aumid", () => n.AppInfo.AppUserModelId);
            Try("  name", () => n.AppInfo.DisplayInfo.DisplayName);
            Try("  generic null", () => n.Notification.Visual.GetBinding("ToastGeneric") is null);
            Try("  bindings", () => string.Join(";", n.Notification.Visual.Bindings.Select(b => b.Template + "=" + string.Join("|", b.GetTextElements().Select(e => e.Text)))));
            Try("  remove", () => { l.RemoveNotification(n.Id); return "ok"; });
        }
        await Task.Delay(500);
        Console.WriteLine("kalan: " + (await l.GetNotificationsAsync(NotificationKinds.Toast)).Count);
        for (var i = 0; i < 2; i++) { Console.WriteLine("caps " + (GetKeyState(0x14) & 1)); keybd_event(0x14, 0, 0, 0); keybd_event(0x14, 0, 2, 0); await Task.Delay(300); }
        Console.WriteLine("caps " + (GetKeyState(0x14) & 1));
        try
        {
            var p = new Windows.Media.Playback.MediaPlayer { IsLoopingEnabled = true, IsMuted = true };
            var item = new Windows.Media.Playback.MediaPlaybackItem(Windows.Media.Core.MediaSource.CreateFromUri(new Uri(@"file:///C:/Windows/Media/Alarm01.wav")));
            var d = item.GetDisplayProperties(); d.Type = Windows.Media.MediaPlaybackType.Music; d.MusicProperties.Title = "Gesi Bağları"; d.MusicProperties.Artist = "Test"; item.ApplyDisplayProperties(d);
            p.MediaFailed += (_, e) => Console.WriteLine("media failed " + e.Error + " " + e.ErrorMessage);
            p.Source = item; p.Play(); await Task.Delay(3000);
            var m = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            foreach (var s in m.GetSessions()) { var mp = await s.TryGetMediaPropertiesAsync(); var t = s.GetTimelineProperties(); Console.WriteLine($"smtc {s.SourceAppUserModelId} {mp.Title} {s.GetPlaybackInfo().PlaybackStatus} {t.Position}/{t.EndTime}"); }
            Console.WriteLine("sessions " + m.GetSessions().Count + " state " + p.PlaybackSession.PlaybackState);
        }
        catch (Exception e) { Console.WriteLine("media EX " + e.Message); }
    }
    static void Send(string tag, string id, string xml, Action<ToastNotification>? f = null) => Try("gonder " + tag, () =>
    { var x = new XmlDocument(); x.LoadXml(xml); var t = new ToastNotification(x); f?.Invoke(t); ToastNotificationManager.CreateToastNotifier(id).Show(t); return "ok"; });
    static void Try(string n, Func<object?> f) { try { Console.WriteLine(n + ": " + f()); } catch (Exception e) { Console.WriteLine($"{n} EX {e.GetType().Name} 0x{e.HResult:X} {e.Message}"); } }
}
