using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

static class Program
{
    static async Task Main()
    {
        var l = UserNotificationListener.Current;
        Try("status", () => l.GetAccessStatus());
        try { Console.WriteLine("request: " + await l.RequestAccessAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10))); } catch (Exception e) { Console.WriteLine("request EX " + e.GetType().Name + " " + e.Message); }
        Try("subscribe", () => { l.NotificationChanged += (_, a) => Console.WriteLine($"EVENT {a.ChangeKind} {a.UserNotificationId}"); return "ok"; });
        await List(l, "before");
        Try("toast", () =>
        {
            var x = new XmlDocument();
            x.LoadXml("<toast><visual><binding template='ToastGeneric'><text>Ayşe Yılmaz</text><text>Toplantı notları</text><text>Gövde</text></binding></visual></toast>");
            var n = ToastNotificationManager.CreateToastNotifier(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe");
            n.Show(new ToastNotification(x));
            return n.Setting;
        });
        for (var i = 0; i < 4; i++) { await Task.Delay(1500); await List(l, "poll" + i); }
    }
    static void Try(string n, Func<object> f) { try { Console.WriteLine(n + ": " + f()); } catch (Exception e) { Console.WriteLine($"{n} EX {e.GetType().Name} 0x{e.HResult:X} {e.Message}"); } }
    static async Task List(UserNotificationListener l, string tag)
    {
        try
        {
            var all = await l.GetNotificationsAsync(NotificationKinds.Toast);
            Console.WriteLine($"{tag}: {all.Count}");
            foreach (var n in all)
            {
                string app = "?", aumid = "?";
                try { app = n.AppInfo.DisplayInfo.DisplayName; aumid = n.AppInfo.AppUserModelId; } catch (Exception e) { app = "EX " + e.Message; }
                var t = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(e => e.Text);
                Console.WriteLine($"  #{n.Id} [{app}] [{aumid}] {n.CreationTime:T} | {string.Join(" | ", t ?? [])}");
            }
        }
        catch (Exception e) { Console.WriteLine($"{tag} EX 0x{e.HResult:X} {e.Message}"); }
    }
}
