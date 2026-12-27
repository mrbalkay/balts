using System.Media;
using System.Windows.Threading;
using YuzerAda.App.Interop;
using YuzerAda.Core.Island;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Todo;

namespace YuzerAda.App.Services;

/// <summary>Zamanı gelen işleri ve Caps Lock değişimini adaya bildirir.</summary>
public sealed class BackgroundWatch : IDisposable
{
    private const int CapsLock = 0x14;

    private readonly DispatcherTimer _keys = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _todos = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly HashSet<TodoItem> _shown = [];
    private bool _capsLock = IsCapsLockOn();

    public BackgroundWatch(AppSettings settings, Action save)
    {
        _keys.Tick += (_, _) =>
        {
            var on = IsCapsLockOn();
            if (on == _capsLock) return;
            _capsLock = on;
            if (settings.Island.CapsLockAlert)
                Alert?.Invoke(new IslandAlert("capslock", on ? "Caps Lock açık" : "Caps Lock kapalı", null));
        };
        _todos.Tick += (_, _) =>
        {
            // "Reminded" ancak kullanıcı kapatınca kaydedilir; bilgisayar kapanırsa hatırlatma açılışta yeniden çıkar.
            var due = TodoRules.Due(settings.Todos, DateTime.Now).Where(_shown.Add).ToList();
            if (due.Count == 0) return;
            SystemSounds.Exclamation.Play();
            foreach (var item in due)
                Reminder?.Invoke(new IslandMessage("Hatırlatma", item.Text,
                    TodoRules.DueText(item, DateTime.Now) + " · kapatmak için tıkla", Sticky: true, Dismissed: () =>
                    {
                        item.Reminded = true;
                        save();
                    }));
        };
        _keys.Start();
        _todos.Start();
    }

    public event Action<IslandAlert>? Alert;
    public event Action<IslandMessage>? Reminder;

    public void Dispose()
    {
        _keys.Stop();
        _todos.Stop();
    }

    private static bool IsCapsLockOn() => (NativeMethods.GetKeyState(CapsLock) & 1) == 1;
}
