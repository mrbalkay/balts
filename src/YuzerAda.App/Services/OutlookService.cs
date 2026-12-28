using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using YuzerAda.App.Interop;
using YuzerAda.Core.Calendar;
using YuzerAda.Core.Mail;

namespace YuzerAda.App.Services;

/// <summary>
/// Açık olan klasik Outlook'a bağlanıp Gelen Kutusu'na düşen e-postaları ve takvimi okur; Windows bildirimlerine gerek kalmaz.
/// Outlook çağrıları bekletebileceği için kendi iş parçacığında çalışır. E-postanın yalnızca göndereni, konusu ve tarihi; randevunun konusu, saati ve yeri okunur.
/// </summary>
public sealed class OutlookService : IDisposable
{
    private const int Inbox = 6;
    private const int Calendar = 9;
    private const int Newest = 15;
    private const int MaxMeetings = 80;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan CalendarInterval = TimeSpan.FromMinutes(1);
    private static readonly string[] Columns = ["EntryID", "SenderName", "Subject", "ReceivedTime", "UnRead"];

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly ManualResetEventSlim _stop = new();
    private readonly MailFeed _feed = new();
    private bool _logged;
    private bool _calendarLogged;
    private long _calendarAt = long.MinValue;

    public OutlookState State { get; private set; }

    public event Action<InboxMail>? Received;

    /// <summary>Bugünün ve gelecek yedi günün randevuları; dakikada bir okunur.</summary>
    public event Action<IReadOnlyList<Meeting>>? CalendarRead;

    public void Start()
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "Outlook" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public void Dispose() => _stop.Set();

    /// <summary>E-postayı Outlook'ta açar.</summary>
    public static void Open(InboxMail mail) => Show(mail.Id, mail.Store, null);

    /// <summary>Randevuyu Outlook'ta açar; yinelenen randevunun yalnızca o günkü örneğini.</summary>
    public static void Open(Meeting meeting) => Show(meeting.Id, null, meeting.Recurring ? meeting.Start : null);

    private static void Show(string id, string? store, DateTime? occurrence)
    {
        NativeMethods.AllowSetForegroundWindow(-1); // Tıklama bize geldi; öne geçme hakkını Outlook'a bırak.
        var thread = new Thread(() =>
        {
            var used = new List<object>();
            try
            {
                if (Connect(start: true) is not { } app) return;
                used.Add(app);
                dynamic session = Use(used, ((dynamic)app).Session);
                dynamic item = Use(used, store is null ? session.GetItemFromID(id) : session.GetItemFromID(id, store));
                if (occurrence is { } start) item = FindOccurrence(used, item, start) ?? item;
                item.Display();
            }
            catch (Exception e)
            {
                Log.Error("Outlook öğesi açılamadı", e);
            }
            finally
            {
                Release(used);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    /// <summary>Dizinin o saatteki örneği; bulunamazsa null (o zaman dizinin kendisi açılır).</summary>
    private static object? FindOccurrence(List<object> used, dynamic series, DateTime start)
    {
        dynamic pattern = Use(used, series.GetRecurrencePattern());
        // Saati değiştirilmiş örnekler dizinin kuralında değil, ayrı bir listededir.
        try
        {
            dynamic exceptions = Use(used, pattern.Exceptions);
            int count = exceptions.Count;
            for (var i = 1; i <= count; i++)
            {
                dynamic exception = Use(used, exceptions.Item(i));
                if ((bool)exception.Deleted) continue;
                dynamic moved = Use(used, exception.AppointmentItem);
                if ((DateTime)moved.Start == start) return moved;
            }
        }
        catch (Exception e) when (!IsBusy(e))
        {
            // Bozuk bir örnek ötekinin açılmasını engellemesin.
        }
        try { return Use(used, pattern.GetOccurrence(start)); }
        catch (Exception e) when (!IsBusy(e)) { return null; }
    }

    private void Run()
    {
        do
        {
            var state = OutlookState.NotRunning;
            try
            {
                state = Poll();
                if (state == OutlookState.Connected) _logged = false;
            }
            catch (Exception e)
            {
                // Outlook açılırken veya bir iletişim kutusu açıkken çağrıları reddeder; sonraki turda düzelir.
                state = State == OutlookState.Connected && IsBusy(e) ? OutlookState.Connected : OutlookState.Failed;
                if (state == OutlookState.Failed && !IsBusy(e) && !_logged)
                {
                    Log.Error("Outlook okunamadı", e);
                    _logged = true;
                }
            }
            State = state;
        }
        while (!_stop.Wait(Interval));
    }

    private OutlookState Poll()
    {
        if (Connect() is not { } app)
            return IsRunning("OUTLOOK") ? OutlookState.Failed : IsRunning("olk") ? OutlookState.NewOutlook : OutlookState.NotRunning;

        // Tutulan başvurular Outlook'un kapanmasını engelleyebilir; her turda bırakılır.
        var used = new List<object> { app };
        try
        {
            dynamic session = Use(used, ((dynamic)app).Session);
            dynamic stores = Use(used, session.Stores);
            int count = stores.Count;
            for (var i = 1; i <= count; i++)
            {
                dynamic store = Use(used, stores.Item(i));
                string storeId = store.StoreID;
                object folder;
                try { folder = Use(used, store.GetDefaultFolder(Inbox)); }
                catch (Exception e) when (!IsBusy(e)) { continue; } // Arşiv ve ortak klasörlerin gelen kutusu yoktur.

                foreach (var mail in _feed.TakeNew(storeId, ReadNewest(used, folder, storeId)))
                    _dispatcher.BeginInvoke(() => Received?.Invoke(mail));
            }
            if (_calendarAt == long.MinValue || Environment.TickCount64 - _calendarAt >= CalendarInterval.TotalMilliseconds) ReadCalendar(used, session);
            return OutlookState.Connected;
        }
        finally
        {
            Release(used);
        }
    }

    /// <summary>Takvimdeki bir sorun e-postaları etkilemez.</summary>
    private void ReadCalendar(List<object> used, dynamic session)
    {
        try
        {
            var from = DateTime.Today;
            dynamic folder = Use(used, session.GetDefaultFolder(Calendar));
            List<Meeting>? meetings = null;
            // Süzgeçteki tarih Windows'un bölge ayarına göre yazılır; Outlook bunu anlamazsa ABD biçimi denenir.
            foreach (var (culture, format) in new[] { (CultureInfo.CurrentCulture, "g"), (CultureInfo.InvariantCulture, "MM/dd/yyyy hh:mm tt") })
            {
                try { meetings = ReadMeetings(used, folder, from, from.AddDays(8), culture, format); }
                catch (Exception e) when (!IsBusy(e) && culture != CultureInfo.InvariantCulture) { continue; }
                break;
            }
            _calendarAt = Environment.TickCount64;
            IReadOnlyList<Meeting> read = meetings ?? [];
            _dispatcher.BeginInvoke(() => CalendarRead?.Invoke(read));
        }
        catch (Exception e) when (!IsBusy(e))
        {
            _calendarAt = Environment.TickCount64;
            if (!_calendarLogged) Log.Error("Outlook takvimi okunamadı", e);
            _calendarLogged = true;
        }
    }

    private static List<Meeting> ReadMeetings(List<object> used, dynamic folder, DateTime from, DateTime to, CultureInfo culture, string format)
    {
        // Sıra önemlidir: yinelenen randevular ancak başlangıca göre sıralandıktan sonra tek tek açılır.
        dynamic all = Use(used, folder.Items);
        all.Sort("[Start]");
        all.IncludeRecurrences = true;
        dynamic items = Use(used, all.Restrict($"[Start] < '{to.ToString(format, culture)}' AND [End] > '{from.ToString(format, culture)}'"));
        List<Meeting> meetings = [];
        object? next = items.GetFirst();
        for (var i = 0; i < MaxMeetings && next is not null; i++, next = items.GetNext())
        {
            dynamic item = Use(used, next);
            try
            {
                DateTime start = item.Start, end = item.End;
                if (start >= to || end < from) continue; // Tarihi yanlış anlamış bir süzgecin fazlası.
                if ((int)item.MeetingStatus is 5 or 7 || (int)item.ResponseStatus == 4) continue; // İptal edilmiş ya da reddedilmiş.
                meetings.Add(new Meeting((string)item.EntryID, item.Subject as string ?? "", start, end, item.Location as string ?? "",
                    (bool)item.AllDayEvent, (bool)item.IsRecurring));
            }
            catch (Exception e) when (!IsBusy(e))
            {
                // Takvimdeki bozuk ya da farklı türden bir öğe ötekileri engellemesin.
            }
        }
        return meetings;
    }

    private static List<InboxMail> ReadNewest(List<object> used, dynamic folder, string storeId)
    {
        dynamic table = Use(used, folder.GetTable());
        dynamic columns = Use(used, table.Columns);
        columns.RemoveAll();
        foreach (var name in Columns) Use(used, columns.Add(name));
        table.Sort("[ReceivedTime]", true);

        var mails = new List<InboxMail>();
        if ((object?)table.GetArray(Newest) is not Array rows || rows.Rank != 2) return mails;
        var column = rows.GetLowerBound(1);
        for (var r = rows.GetLowerBound(0); r <= rows.GetUpperBound(0); r++)
        {
            object? Cell(int i) => rows.GetValue(r, column + i);
            if (Cell(0) is not string id || Cell(3) is not DateTime at) continue;
            mails.Add(new InboxMail(id, Cell(1) as string ?? "", Cell(2) as string ?? "", at, Cell(4) is true, storeId));
        }
        return mails;
    }

    /// <param name="start">Kullanıcı bir öğeye tıkladıysa kapalı Outlook açılır; arka plandaki okuma onu asla açmaz.</param>
    private static object? Connect(bool start = false)
    {
        if (NativeMethods.CLSIDFromProgID("Outlook.Application", out var clsid) != 0) return null; // Klasik Outlook kurulu değil.
        if (NativeMethods.GetActiveObject(clsid, 0, out var app) == 0) return app;
        // Outlook kendini ancak bir kez arka plana geçince kaydeder. Penceresi açıksa oluşturma isteği o kopyaya bağlanır.
        return start || HasWindow("OUTLOOK") ? Activator.CreateInstance(Type.GetTypeFromCLSID(clsid)!) : null;
    }

    private static bool IsRunning(string name) => Any(name, _ => true);

    private static bool HasWindow(string name) => Any(name, p => p.MainWindowHandle != 0);

    private static bool Any(string name, Func<Process, bool> test)
    {
        var processes = Process.GetProcessesByName(name);
        try { return processes.Any(test); }
        catch (InvalidOperationException) { return false; } // Bu sırada kapandı.
        finally { foreach (var p in processes) p.Dispose(); }
    }

    private static object Use(List<object> used, object value)
    {
        if (Marshal.IsComObject(value)) used.Add(value);
        return value;
    }

    private static void Release(List<object> used)
    {
        for (var i = used.Count - 1; i >= 0; i--)
        {
            try { Marshal.ReleaseComObject(used[i]); }
            catch (Exception) { /* Outlook kapanmış olabilir. */ }
        }
    }

    // RPC_E_CALL_REJECTED, RPC_E_SERVERCALL_RETRYLATER, RPC_S_SERVER_UNAVAILABLE, RPC_E_DISCONNECTED
    private static bool IsBusy(Exception e) =>
        (uint)e.HResult is 0x80010001 or 0x8001010A or 0x800706BA or 0x80010108;
}
