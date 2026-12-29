using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using YuzerAda.App.Services;
using YuzerAda.Core.Capture;
using YuzerAda.Core.Island;
using YuzerAda.Core.Layout;

namespace YuzerAda.App.Capture;

public enum ShotKind { Region, Window, Screen, Last, All, Text }

/// <summary>Ekran görüntüsünü alır ve ayarda seçilen yere gönderir: düzenleyici, pano, dosya.</summary>
public sealed class ScreenshotService(ShotSettings settings, MonitorService monitors, Action save)
{
    // Ada, açık menü ve palet ekrandan silinsin diye beklenen süre.
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(150);

    private bool _busy;

    /// <summary>Çekim anında adayı gizler (true) ve geri getirir (false).</summary>
    public Action<bool>? HideIsland { get; set; }

    /// <summary>Adanın pencere tanıtıcısı; "etkin pencere" ve "farenin altındaki pencere" sayılmaz.</summary>
    public Func<nint>? Island { get; set; }

    public event Action<IslandMessage>? Message;

    public static string Folder(ShotSettings settings) => settings.Folder.Length > 0 ? settings.Folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Ekran Görüntüleri");

    /// <summary>Klasör yoksa oluşturulur; kayıt ve açma pencereleri olmayan klasörden başlayamaz.</summary>
    public static string ReadyFolder(ShotSettings settings)
    {
        var folder = Folder(settings);
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Log.Error("Ekran görüntüsü klasörü açılamadı", e);
        }
        return folder;
    }

    public async void Take(ShotKind kind)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await TakeAsync(kind);
        }
        catch (Exception e)
        {
            Log.Error("Ekran görüntüsü alınamadı", e);
            Say("Ekran görüntüsü alınamadı", "ayrıntı error.log dosyasında");
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task TakeAsync(ShotKind kind)
    {
        var screens = monitors.All();
        if (screens.Count == 0) return;
        var whole = Union(screens.Select(m => m.Bounds));
        var island = Island?.Invoke() ?? 0;
        var taken = DateTime.Now;

        // Etkin pencere, ada gizlenip düzenleyici açılmadan önce sorulur.
        await Task.Delay(kind == ShotKind.Window ? 60 : 1);
        var area = kind switch
        {
            ShotKind.Window => ScreenGrab.Foreground(island),
            ShotKind.Screen => MonitorUnderMouse(screens),
            ShotKind.Last => ShotFiles.LastRegion(settings, whole),
            _ => whole,
        };
        // İlk kullanımda "son bölge" yoktur; bölge seçtirilir.
        if (kind == ShotKind.Last && area is null) (kind, area) = (ShotKind.Region, whole);
        if (area is null)
        {
            Say("Etkin pencere yok", "önce bir pencereye tıkla");
            return;
        }
        area = ShotMath.Pixels(ShotMath.Intersect(area.Value, whole));
        if (area is not { Width: >= 1, Height: >= 1 }) return;

        var picks = kind is ShotKind.Region or ShotKind.Text;
        BitmapSource image;
        IReadOnlyList<Box> windows;
        var hide = !settings.ShowIsland;
        if (hide) HideIsland?.Invoke(true);
        try
        {
            await Task.Delay(Settle);
            windows = picks ? ScreenGrab.Windows(island) : [];
            image = ScreenGrab.Take(area.Value);
        }
        finally
        {
            if (hide) HideIsland?.Invoke(false);
        }

        if (picks)
        {
            if (await RegionWindow.PickAsync(image, whole, windows, [.. screens.Select(m => m.Bounds)]) is not { } picked)
            {
                Release();
                return;
            }
            if (kind == ShotKind.Region) settings.LastRegion = [(int)picked.X, (int)picked.Y, (int)picked.Width, (int)picked.Height];
            save();
            image = Cut(image, new Int32Rect((int)(picked.X - whole.X), (int)(picked.Y - whole.Y), (int)picked.Width, (int)picked.Height));
        }
        if (kind == ShotKind.Text) await CopyTextAsync(image);
        else Deliver(image, taken);
        Release(); // Bütün ekranın görüntüsü.
    }

    /// <summary>Ada açıkken de kaybolmasın diye kısa uyarı değil ileti gösterilir.</summary>
    private void Say(string title, string text) => Message?.Invoke(new IslandMessage("Ekran", title, text, Glow: false));

    private async Task CopyTextAsync(BitmapSource image)
    {
        var (text, isTurkish) = await TextReader.ReadAsync(image);
        if (text is null)
        {
            Message?.Invoke(new IslandMessage("Ekran", "Metin tanıma dili kurulu değil", "Windows'a eklemek için tıkla", Dismissed: () => AppLauncher.Open("ms-settings:regionlanguage"), Glow: false));
            return;
        }
        if (text.Length == 0) Say("Yazı bulunamadı", "daha yakından ve düz bir bölge seç");
        else if (!ClipboardService.TryCopy(text)) Say("Kopyalanamadı", "pano başka bir programın elinde");
        else Say(isTurkish ? "Metin kopyalandı" : "Metin kopyalandı · Türkçe dili kurulu değil", text.ReplaceLineEndings(" "));
    }

    private void Deliver(BitmapSource image, DateTime taken)
    {
        if (settings.Target == ShotTarget.Editor)
        {
            var editor = new EditorWindow(image, settings, save, taken);
            editor.Closed += (_, _) => Release();
            editor.Show();
            editor.Activate();
            return;
        }
        var copied = settings.Target != ShotTarget.File && TryCopy(image);
        if (settings.Target == ShotTarget.Clipboard)
        {
            Say(copied ? "Ekran görüntüsü kopyalandı" : "Kopyalanamadı", copied ? $"{image.PixelWidth} × {image.PixelHeight}" : "pano başka bir programın elinde");
            return;
        }
        var folder = Folder(settings);
        try
        {
            var path = Path.Combine(folder, ShotFiles.Name(taken, name => File.Exists(Path.Combine(folder, name))));
            ShotRenderer.Save(image, path);
            Message?.Invoke(new IslandMessage("Ekran", copied ? "Kopyalandı ve kaydedildi" : "Ekran görüntüsü kaydedildi", Path.GetFileName(path) + " · açmak için tıkla", Dismissed: () => AppLauncher.Open(path), Glow: false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Log.Error("Ekran görüntüsü kaydedilemedi", e);
            Message?.Invoke(new IslandMessage("Ekran", copied ? "Kopyalandı ama kaydedilemedi" : "Kaydedilemedi", folder));
        }
    }

    public static bool TryCopy(BitmapSource image)
    {
        var data = new DataObject();
        data.SetImage(image);
        // Tarayıcı ve sohbet programları PNG'yi yeğler.
        var png = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(png);
        data.SetData("PNG", png, false);
        try
        {
            Clipboard.SetDataObject(data, copy: true);
            return true;
        }
        catch (ExternalException e)
        {
            Log.Error("Ekran görüntüsü kopyalanamadı", e);
            return false;
        }
    }

    /// <summary>Kesilen parça kendi belleğine kopyalanır; yoksa bütün ekranın görüntüsü düzenleyici kapanana kadar tutulurdu.</summary>
    private static WriteableBitmap Cut(BitmapSource image, Int32Rect area)
    {
        var part = new WriteableBitmap(new CroppedBitmap(image, area));
        part.Freeze();
        return part;
    }

    private static Box? MonitorUnderMouse(IReadOnlyList<MonitorInfo> screens) =>
        Interop.NativeMethods.GetCursorPos(out var p) && ShotFiles.WindowAt([.. screens.Select(m => m.Bounds)], new Dot(p.X, p.Y)) is { } hit ? hit : screens[0].Bounds;

    private static Box Union(IEnumerable<Box> boxes)
    {
        var all = boxes.ToList();
        double x = all.Min(b => b.X), y = all.Min(b => b.Y);
        return new Box(x, y, all.Max(b => b.Right) - x, all.Max(b => b.Bottom) - y);
    }

    /// <summary>
    /// Görüntüler onlarca megabayttır ama çöp toplayıcının görmediği bellektedir; kendiliğinden toplanması çok gecikir.
    /// </summary>
    private static void Release() => Dispatcher.CurrentDispatcher.BeginInvoke(() =>
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }, DispatcherPriority.ApplicationIdle);
}
