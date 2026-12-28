using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using YuzerAda.Core.Island;
using YuzerAda.Core.Mail;
using YuzerAda.Core.Notifications;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

public sealed record NotificationEntry(uint Id, string? AppId, string App, IReadOnlyList<string> Lines, DateTime Time, InboxMail? Mail = null);

/// <summary>
/// Diğer uygulamaların bildirimlerini okur. NotificationChanged olayı paketsiz uygulamada çalışmadığı için yoklama yapar.
/// </summary>
public sealed class NotificationService : IDisposable
{
    private const string OutlookId = "yuzerada:outlook";
    private static readonly TimeSpan SameMail = TimeSpan.FromMinutes(3);
    private const string OwnAppId = "YuzerAda.Ada";
    private static readonly TimeSpan Normal = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Waiting = TimeSpan.FromSeconds(5);

    private readonly NotificationSettings _settings;
    private readonly OutlookService _outlook;
    private readonly Action _save;
    private uint _nextMailId = uint.MaxValue;
    private readonly NotificationFeed _feed = new();
    private readonly Dictionary<uint, NotificationEntry> _entries = [];
    private readonly HashSet<uint> _unread = [];
    private readonly DispatcherTimer _timer = new() { Interval = Normal };
    private UserNotificationListener? _listener;
    private TaskCompletionSource? _test;
    private bool _hinted;
    private bool _busy;
    private int _failures;

    public NotificationService(NotificationSettings settings, OutlookService outlook, Action save)
    {
        (_settings, _outlook, _save) = (settings, outlook, save);
        outlook.Received += OnMail;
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

        // Outlook'a bağlanmasına süre tanı. Outlook izinsiz çalışır, ama diğer programlar için izin yine gerekir.
        await Task.Delay(TimeSpan.FromSeconds(15));
        if (_settings.Enabled && !HasAccess && !(_outlook.State == OutlookState.Connected && _settings.AccessHintDismissed))
        {
            Received?.Invoke(new IslandMessage("İzin ver", "Chrome ve diğer bildirimler için Windows izni gerekli", "", Sticky: true, Dismissed: () =>
            {
                _hinted = true;
                _settings.AccessHintDismissed = true;
                _save();
                OpenWindowsSettings();
            }));
        }
    }

    private void OnMail(InboxMail mail)
    {
        if (_settings.Remember(OutlookId, "Outlook"))
        {
            _save();
            Changed?.Invoke();
        }
        if (!_settings.IsAllowed(OutlookId)) return;
        // Aynı e-posta Windows bildirimi olarak daha önce gösterilmiş olabilir.
        if (_entries.Values.Any(e => e.Mail is null && IsRecent(e) && MailRules.IsMail(e.App) && MailRules.IsSame(e.Lines, mail.Subject))) return;

        string[] lines = [mail.Sender.Length > 0 ? mail.Sender : "Yeni e-posta", mail.Subject.Length > 0 ? mail.Subject : "(Konu yok)"];
        var entry = new NotificationEntry(_nextMailId--, null, "Outlook", lines, DateTime.Now, mail);
        _entries[entry.Id] = entry;
        _unread.Add(entry.Id);
        EntriesChanged?.Invoke();
        if (IsQuiet(isMail: true)) return;
        Received?.Invoke(NotificationText.ToMessage(entry.App, lines, _settings.SenderOnly)! with { Dismissed = () => Open(entry) });
    }

    private static bool IsRecent(NotificationEntry e) => (DateTime.Now - e.Time).Duration() < SameMail;

    private bool IsQuiet(bool isMail) =>
        !_settings.ShowDuringDoNotDisturb && !(isMail && _settings.MailDuringDoNotDisturb) && DoNotDisturb.IsOn();

    /// <summary>E-postayı veya bildirimi gönderen uygulamayı açar; açılabildiyse listeden siler.</summary>
    public void Open(NotificationEntry entry)
    {
        if (entry.Mail is { } mail) OutlookService.Open(mail);
        else if (!AppLauncher.OpenApp(entry.AppId)) return;
        Remove(entry.Id);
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
        try { if (_entries.TryGetValue(id, out var entry) && entry.Mail is null) _listener?.RemoveNotification(id); }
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
        var outlook = NotificationDiagnosis.ExplainOutlook(_outlook.State);
        return (outlook + " " + NotificationDiagnosis.Explain(HasAccess, windowsOn, received, DoNotDisturb.IsOn(), _settings.ShowDuringDoNotDisturb)).Trim();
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
                var toasts = _entries.Values.Where(e => e.Mail is null || !_settings.Enabled).Select(e => e.Id).ToList();
                foreach (var id in toasts)
                {
                    _entries.Remove(id);
                    _unread.Remove(id);
                }
                if (toasts.Count > 0) EntriesChanged?.Invoke();
            }

            if (access != HasAccess)
            {
                HasAccess = access;
                if (access && _hinted) Received?.Invoke(new IslandMessage("Yüzer Ada", "Bildirimler açık", "Chrome ve diğerleri artık adada görünür"));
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
        var appsChanged = false;
        var listChanged = false;

        foreach (var gone in _entries.Values.Where(e => e.Mail is null && !current.Contains(e.Id)).Select(e => e.Id).ToList())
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

            // Outlook'tan doğrudan okunan e-postanın bildirimi ikinci kez gösterilmez.
            var isMail = MailRules.IsMail(name);
            if (isMail && _entries.Values.Any(e => e.Mail is { } m && IsRecent(e) && MailRules.IsSame(entry.Lines, m.Subject))) return;

            _entries[n.Id] = entry;
            listChanged = true;
            if (isBaseline) return;
            _unread.Add(n.Id);
            if (!IsQuiet(isMail)) Received?.Invoke(message with { AppId = appId });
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
