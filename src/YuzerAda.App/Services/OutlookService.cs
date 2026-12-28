using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using YuzerAda.App.Interop;
using YuzerAda.Core.Mail;

namespace YuzerAda.App.Services;

/// <summary>
/// Açık olan klasik Outlook'a bağlanıp Gelen Kutusu'na düşen e-postaları okur; Windows bildirimlerine gerek kalmaz.
/// Outlook çağrıları bekletebileceği için kendi iş parçacığında çalışır. Yalnızca gönderen, konu ve tarih okunur.
/// </summary>
public sealed class OutlookService : IDisposable
{
    private const int Inbox = 6;
    private const int Newest = 15;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(4);
    private static readonly string[] Columns = ["EntryID", "SenderName", "Subject", "ReceivedTime", "UnRead"];

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly ManualResetEventSlim _stop = new();
    private readonly MailFeed _feed = new();
    private bool _logged;

    public OutlookState State { get; private set; }

    public event Action<InboxMail>? Received;

    public void Start()
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "Outlook" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public void Dispose() => _stop.Set();

    /// <summary>E-postayı Outlook'ta açar.</summary>
    public static void Open(InboxMail mail)
    {
        NativeMethods.AllowSetForegroundWindow(-1); // Tıklama bize geldi; öne geçme hakkını Outlook'a bırak.
        var thread = new Thread(() =>
        {
            var used = new List<object>();
            try
            {
                if (Connect() is not { } app) return;
                used.Add(app);
                dynamic session = Use(used, ((dynamic)app).Session);
                dynamic item = Use(used, session.GetItemFromID(mail.Id, mail.Store));
                item.Display();
            }
            catch (Exception e)
            {
                Log.Error("E-posta açılamadı", e);
            }
            finally
            {
                Release(used);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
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
            return OutlookState.Connected;
        }
        finally
        {
            Release(used);
        }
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

    private static object? Connect()
    {
        if (NativeMethods.CLSIDFromProgID("Outlook.Application", out var clsid) != 0) return null; // Klasik Outlook kurulu değil.
        if (NativeMethods.GetActiveObject(clsid, 0, out var app) == 0) return app;
        // Outlook kendini ancak bir kez arka plana geçince kaydeder. Penceresi açıksa oluşturma isteği o kopyaya bağlanır.
        return HasWindow("OUTLOOK") ? Activator.CreateInstance(Type.GetTypeFromCLSID(clsid)!) : null;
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
