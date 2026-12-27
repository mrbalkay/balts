using System.Diagnostics;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using YuzerAda.Core.Island;
using YuzerAda.Core.Notifications;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>
/// Diğer uygulamaların bildirimlerini okur. NotificationChanged olayı paketsiz uygulamada çalışmadığı için yoklama yapar.
/// </summary>
public sealed class NotificationService : IDisposable
{
    private static readonly TimeSpan Normal = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Waiting = TimeSpan.FromSeconds(10);

    private readonly NotificationSettings _settings;
    private readonly Action _save;
    private readonly NotificationFeed _feed = new();
    private readonly DispatcherTimer _timer = new() { Interval = Normal };
    private UserNotificationListener? _listener;
    private bool _busy;
    private bool _failed;

    public NotificationService(NotificationSettings settings, Action save)
    {
        (_settings, _save) = (settings, save);
        _timer.Tick += async (_, _) => await PollAsync();
    }

    public bool HasAccess { get; private set; }

    public event Action<IslandMessage>? Received;

    /// <summary>İzin durumu veya bilinen uygulamalar değişti.</summary>
    public event Action? Changed;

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
            Received?.Invoke(new IslandMessage("Yüzer Ada", "E-postaları burada gör", "Tepsi menüsü → Bildirimler → İzin ver"));
        }
    }

    public void Dispose() => _timer.Stop();

    public static void OpenWindowsSettings() =>
        Process.Start(new ProcessStartInfo("ms-settings:privacy-notifications") { UseShellExecute = true });

    private async Task PollAsync()
    {
        if (_busy || _listener is null) return;
        _busy = true;
        try
        {
            var access = _listener.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed;
            _timer.Interval = access ? Normal : Waiting;
            if (!access || !_settings.Enabled) _feed.Reset(); // Yeniden açılınca eskiler birden dökülmesin.
            else await ReadAsync(_listener);

            if (access != HasAccess)
            {
                HasAccess = access;
                Changed?.Invoke();
            }
            _failed = false;
        }
        catch (Exception e)
        {
            if (!_failed) Log.Error("Bildirimler okunamadı", e);
            _failed = true;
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
        var quiet = DoNotDisturb.IsOn();
        var appsChanged = false;

        foreach (var n in all.Where(n => isBaseline || fresh.Contains(n.Id)).OrderBy(n => n.CreationTime))
        {
            if (Identify(n) is not { } app) continue;
            appsChanged |= _settings.Remember(app.Id, app.Name);
            if (isBaseline || quiet || !_settings.IsAllowed(app.Id)) continue;
            if (NotificationText.ToMessage(app.Name, Lines(n), _settings.SenderOnly) is { } message) Received?.Invoke(message);
        }

        if (!appsChanged) return;
        _save();
        Changed?.Invoke();
    }

    private static (string Id, string Name)? Identify(UserNotification n)
    {
        try
        {
            var id = n.AppInfo.AppUserModelId;
            var name = n.AppInfo.DisplayInfo.DisplayName;
            return string.IsNullOrEmpty(id) ? null : (id, string.IsNullOrWhiteSpace(name) ? id : name);
        }
        catch (Exception)
        {
            return null; // Uygulama bu sırada kaldırılmış olabilir.
        }
    }

    private static IReadOnlyList<string> Lines(UserNotification n)
    {
        try
        {
            return n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements()
                .Select(e => e.Text ?? "").ToList() ?? [];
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
