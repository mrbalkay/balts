using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using YuzerAda.Core.Island;
using YuzerAda.Core.Notifications;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

public sealed record NotificationEntry(uint Id, string? AppId, string App, IReadOnlyList<string> Lines, DateTime Time);

/// <summary>
/// Diğer uygulamaların bildirimlerini okur. NotificationChanged olayı paketsiz uygulamada çalışmadığı için yoklama yapar.
/// </summary>
public sealed class NotificationService : IDisposable
{
    private const string OwnAppId = "YuzerAda.Ada";
    private static readonly TimeSpan Normal = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Waiting = TimeSpan.FromSeconds(5);

    private readonly NotificationSettings _settings;
    private readonly Action _save;
    private readonly NotificationFeed _feed = new();
    private readonly Dictionary<uint, NotificationEntry> _entries = [];
    private readonly HashSet<uint> _unread = [];
    private readonly DispatcherTimer _timer = new() { Interval = Normal };
    private UserNotificationListener? _listener;
    private TaskCompletionSource? _test;
    private bool _busy;
    private int _failures;

    public NotificationService(NotificationSettings settings, Action save)
    {
        (_settings, _save) = (settings, save);
        _timer.Tick += async (_, _) => await PollAsync();
    }

    public bool HasAccess { get; private set; }
    public int UnreadCount => _unread.Count;
    public IReadOnlyList<NotificationEntry> Entries => [.. _entries.Values.OrderByDescending(e => e.Time)];

    public event Action<IslandMessage>? Received;

    /// <summary>İzin durumu veya bilinen uygulamalar değişti.</summary>
    public event Action? Changed;

    /// <summary>Liste veya okunmamış sayısı değişti.</summary>
    public event Action? EntriesChanged;

    public async Task StartAsync()
    {
        try
        {
            _listener = UserNotificationListener.Current;
            // Windows daha önce sormadıysa kullanıcıya sorar.
            if (_settings.Enabled && _listener.GetAccessStatus() == UserNotificationListenerAccessStatus.Unspecified)
                await _listener.RequestAccessAsync();
        }
        catch (Exception e)
        {
            Log.Error("Bildirim erişimi başlatılamadı", e);
            if (_listener is null) return;
        }
        await PollAsync();
        _timer.Start();

        if (_settings.Enabled && !HasAccess && !_settings.AccessHintShown)
        {
            _settings.AccessHintShown = true;
            _save();
            Received?.Invoke(new IslandMessage("Yüzer Ada", "E-postaları burada görmek için", "adanın üzerine gel → zil → İzin ver"));
        }
    }

    public void Dispose() => _timer.Stop();

    public static void OpenWindowsSettings() => AppLauncher.Open("ms-settings:privacy-notifications");

    public void MarkRead()
    {
        if (_unread.Count == 0) return;
        _unread.Clear();
        EntriesChanged?.Invoke();
    }

    /// <summary>Windows bildirim merkezinden de siler.</summary>
    public void Remove(uint id)
    {
        try { _listener?.RemoveNotification(id); }
        catch (Exception) { /* Zaten silinmiş olabilir. */ }
        _entries.Remove(id);
        _unread.Remove(id);
        EntriesChanged?.Invoke();
    }

    public void Clear()
    {
        foreach (var id in _entries.Keys.ToList()) Remove(id);
    }

    /// <summary>Kendine sessiz bir bildirim yollayıp okuyabildiğini sınar; sonucu düz cümleyle döndürür.</summary>
    public async Task<string> TestAsync()
    {
        await PollAsync();
        var (windowsOn, received) = (true, false);
        if (HasAccess)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + OwnAppId))
                    key.SetValue("DisplayName", "Yüzer Ada");
                var xml = new XmlDocument();
                xml.LoadXml("<toast><visual><binding template='ToastGeneric'><text>Deneme</text></binding></visual></toast>");
                var notifier = ToastNotificationManager.CreateToastNotifier(OwnAppId);
                _test = new TaskCompletionSource();
                notifier.Show(new ToastNotification(xml) { SuppressPopup = true, ExpirationTime = DateTimeOffset.Now.AddMinutes(1) });
                windowsOn = notifier.Setting == NotificationSetting.Enabled;
                for (var i = 0; i < 12 && !received; i++)
                {
                    await Task.Delay(500);
                    await PollAsync();
                    received = _test.Task.IsCompleted;
                }
            }
            catch (Exception e)
            {
                Log.Error("Bildirim denemesi yapılamadı", e);
            }
            finally
            {
                _test = null;
            }
        }
        return NotificationDiagnosis.Explain(HasAccess, windowsOn, received, DoNotDisturb.IsOn(), _settings.ShowDuringDoNotDisturb);
    }

    private async Task PollAsync()
    {
        if (_busy || _listener is null) return;
        _busy = true;
        try
        {
            var access = _listener.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed;
            _timer.Interval = access ? Normal : Waiting;
            if (access && _settings.Enabled)
            {
                await ReadAsync(_listener);
            }
            else
            {
                _feed.Reset(); // Yeniden açılınca eskiler birden dökülmesin.
                if (_entries.Count > 0)
                {
                    _entries.Clear();
                    _unread.Clear();
                    EntriesChanged?.Invoke();
                }
            }

            if (access != HasAccess)
            {
                HasAccess = access;
                Changed?.Invoke();
                EntriesChanged?.Invoke();
            }
            _failures = 0;
        }
        catch (Exception e)
        {
            // Gezgin yeniden başlarken kısa süre okunamaz; yalnızca süren sorun yazılır.
            if (++_failures == 10) Log.Error("Bildirimler okunamadı", e);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task ReadAsync(UserNotificationListener listener)
    {
        var all = await listener.GetNotificationsAsync(NotificationKinds.Toast);
        var isBaseline = !_feed.HasBaseline;
        var fresh = _feed.TakeNew([.. all.Select(n => n.Id)]).ToHashSet();
        var current = all.Select(n => n.Id).ToHashSet();
        var quiet = !_settings.ShowDuringDoNotDisturb && DoNotDisturb.IsOn();
        var appsChanged = false;
        var listChanged = false;

        foreach (var gone in _entries.Keys.Where(id => !current.Contains(id)).ToList())
        {
            _entries.Remove(gone);
            _unread.Remove(gone);
            listChanged = true;
        }

        foreach (var n in all.Where(n => isBaseline || fresh.Contains(n.Id)).OrderBy(n => n.Id))
        {
            try { Take(n); }
            catch (Exception) { /* Bu sırada silinen bildirim, diğerlerini engellemesin. */ }
        }

        if (listChanged) EntriesChanged?.Invoke();
        if (!appsChanged) return;
        _save();
        Changed?.Invoke();

        void Take(UserNotification n)
        {
            var (appId, name) = Identify(n);
            if (appId == OwnAppId)
            {
                _test?.TrySetResult();
                listener.RemoveNotification(n.Id);
                return;
            }
            if (appId is not null) appsChanged |= _settings.Remember(appId, name);
            var entry = new NotificationEntry(n.Id, appId, name, Lines(n), n.CreationTime.LocalDateTime);
            if (NotificationText.ToMessage(name, entry.Lines, _settings.SenderOnly) is not { } message) return;
            if (appId is not null && !_settings.IsAllowed(appId)) return;

            _entries[n.Id] = entry;
            listChanged = true;
            if (isBaseline) return;
            _unread.Add(n.Id);
            if (!quiet) Received?.Invoke(message with { AppId = appId });
        }
    }

    /// <summary>Kendini Windows'a kaydetmeyen uygulamalarda kimlik okunamaz; bildirim yine de gösterilir.</summary>
    private static (string? Id, string Name) Identify(UserNotification n)
    {
        string? id = null;
        try
        {
            id = n.AppInfo?.AppUserModelId;
            var name = n.AppInfo?.DisplayInfo?.DisplayName;
            if (!string.IsNullOrWhiteSpace(name)) return (id, name);
        }
        catch (Exception)
        {
            // Aşağıdaki genel ad kullanılır.
        }
        return (string.IsNullOrEmpty(id) ? null : id, "Bildirim");
    }

    private static IReadOnlyList<string> Lines(UserNotification n)
    {
        try
        {
            var visual = n.Notification.Visual;
            var binding = visual.GetBinding(KnownNotificationBindings.ToastGeneric) ?? visual.Bindings.FirstOrDefault();
            return binding?.GetTextElements().Select(e => e.Text ?? "").ToList() ?? [];
        }
        catch (Exception)
        {
            return []; // Bildirim bu sırada silinmiş olabilir.
        }
    }
}

internal static class DoNotDisturb
{
    /// <summary>Windows bunu yalnızca Windows 11'de bildirir; bilinmiyorsa kapalı sayılır.</summary>
    public static bool IsOn()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621)) return false;
        try
        {
            return ToastNotificationManager.GetDefault().NotificationMode != ToastNotificationMode.Unrestricted;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
