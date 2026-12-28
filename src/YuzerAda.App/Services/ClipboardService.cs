using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using YuzerAda.App.Interop;
using YuzerAda.Core.Collections;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Services;

/// <summary>Kopyalanan metinleri bellekte tutar. Uygulamaların "kaydetme" işaretine uyar (parola yöneticileri bunu kullanır).</summary>
public sealed class ClipboardService : IDisposable
{
    private readonly IslandSettings _settings;
    private readonly HwndSource _window;

    public ClipboardService(IslandSettings settings)
    {
        _settings = settings;
        _window = new HwndSource(new HwndSourceParameters("YuzerAdaPano") { ParentWindow = -3 }); // Yalnızca ileti penceresi.
        _window.AddHook(OnMessage);
        NativeMethods.AddClipboardFormatListener(_window.Handle);
    }

    public ClipboardHistory History { get; } = new();

    public event Action? Changed;

    public void Dispose() => _window.Dispose();

    public void Remove(string text)
    {
        History.Remove(text);
        Changed?.Invoke();
    }

    public void Clear()
    {
        History.Clear();
        Changed?.Invoke();
    }

    /// <summary>Pano başka bir programın elindeyken Windows hata verir; o zaman false döner.</summary>
    /// <param name="isSecret">Parola: adanın ve Windows'un pano geçmişine, buluttaki panoya girmez.</param>
    public static bool TryCopy(string text, bool isSecret = false)
    {
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, text);
        if (isSecret)
            foreach (var mark in new[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
                data.SetData(mark, new MemoryStream(new byte[4]));
        try
        {
            Clipboard.SetDataObject(data, copy: true);
            return true;
        }
        catch (ExternalException e)
        {
            Log.Error("Panoya kopyalanamadı", e);
            return false;
        }
    }

    private nint OnMessage(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_CLIPBOARDUPDATE && _settings.ClipboardHistory) _ = ReadAsync();
        return 0;
    }

    private async Task ReadAsync()
    {
        // Kopyalayan uygulama panoyu bir süre daha açık tutabilir.
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await Task.Delay(80 * (attempt + 1));
            try
            {
                var data = Clipboard.GetDataObject();
                if (data is null || IsPrivate(data) || !data.GetDataPresent(DataFormats.UnicodeText)) return;
                if (data.GetData(DataFormats.UnicodeText) is string text) History.Add(text);
                Changed?.Invoke();
                return;
            }
            catch (Exception e) when (e is ExternalException or OutOfMemoryException)
            {
                // Yeniden denenecek.
            }
        }
    }

    private static bool IsPrivate(IDataObject data)
    {
        if (data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing", false) ||
            data.GetDataPresent("Clipboard Viewer Ignore", false)) return true;
        return data.GetDataPresent("CanIncludeInClipboardHistory", false) &&
            data.GetData("CanIncludeInClipboardHistory", false) is Stream s && s.ReadByte() == 0;
    }
}
