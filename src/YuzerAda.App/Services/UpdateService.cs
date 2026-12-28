using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Threading;
using YuzerAda.Core.Updates;

namespace YuzerAda.App.Services;

/// <summary>
/// GitHub'daki son sürüme günde bir kez bakar. Kurulum yalnızca kullanıcı onaylayınca başlar: dosya indirilir, özeti
/// karşılaştırılır, sonra indirilen kopya bu programın yerine kendini yazıp yeniden açar.
/// </summary>
public sealed class UpdateService : IDisposable
{
    private const string Feed = "https://api.github.com/repos/mrbalkay/balts/releases/latest";
    private const string Source = "https://github.com/mrbalkay/balts/releases/download/";
    private static readonly string Staging = Path.Combine(Log.Folder, "guncelleme");

    private readonly UpdateSettings _settings;
    private readonly HttpClient _http;
    private readonly Action _save;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly CancellationTokenSource _stop = new();
    private readonly string _feed = Feed, _source = Source;
    private Version? _told; // Bu oturumda haber verilen sürüm.
    private bool _busy;

    public UpdateService(UpdateSettings settings, HttpClient http, Action save)
    {
        (_settings, _http, _save) = (settings, http, save);
        // CI, güncellemeyi kendi bilgisayarındaki bir sunucuyla dener; başka bir yer kabul edilmez.
        if (Environment.GetEnvironmentVariable("YUZERADA_UPDATE_TEST") is { } test && Uri.TryCreate(test, UriKind.Absolute, out var uri) && uri.Host == "127.0.0.1")
            (_feed, _source) = (test, uri.GetLeftPart(UriPartial.Authority) + "/");
        _timer.Tick += async (_, _) =>
        {
            _timer.Interval = TimeSpan.FromHours(24);
            if (_settings.Check) await CheckAsync();
        };
    }

    public static Version Current => UpdateInfo.Three(Assembly.GetExecutingAssembly().GetName().Version!);

    /// <summary>Kurulabilecek yeni sürüm; yoksa null.</summary>
    public UpdateInfo? Available { get; private set; }

    /// <summary>Daha önce haber verilmemiş bir sürüm bulundu.</summary>
    public event Action<UpdateInfo>? Found;

    public event Action? Changed;

    public void Start()
    {
        _ = Task.Run(CleanAsync);
        _timer.Start();
    }

    public void Dispose()
    {
        _timer.Stop();
        _stop.Cancel();
    }

    /// <summary>Kullanıcı haberi gördü; bu sürüm için bir daha kendiliğinden söylenmez.</summary>
    public void Seen(UpdateInfo update)
    {
        if (_settings.Announced == update.Version.ToString()) return;
        _settings.Announced = update.Version.ToString();
        _save();
    }

    /// <summary>GitHub'a ulaşılamadıysa false.</summary>
    public async Task<bool> CheckAsync()
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _feed);
            request.Headers.Add("User-Agent", "YuzerAda"); // GitHub adsız istemciyi geri çevirir.
            request.Headers.Add("Accept", "application/vnd.github+json");
            using var response = await _http.SendAsync(request, _stop.Token);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return true; // Henüz sürüm yayımlanmamış.
            if (!response.IsSuccessStatusCode) return false;
            Available = UpdateInfo.Read(await response.Content.ReadAsStringAsync(_stop.Token), Current, _source);
            Changed?.Invoke();
            if (Available is { } update && _settings.Announced != update.Version.ToString() && _told != update.Version)
            {
                _told = update.Version;
                Found?.Invoke(update);
            }
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException)
        {
            return false; // İnternet yok; yarın yeniden bakılır.
        }
    }

    /// <summary>İndirir, denetler ve kurulumu başlatır. Başarılıysa null döner ve uygulama kapanmalıdır; değilse gösterilecek ileti.</summary>
    /// <param name="canQuit">İndirme bitince sorulur: açık işler kapatılabildi mi?</param>
    public async Task<string?> InstallAsync(UpdateInfo update, Func<bool> canQuit)
    {
        if (_busy) return "Güncelleme zaten indiriliyor.";
        _busy = true;
        try
        {
            var target = Environment.ProcessPath!;
            if (!File.Exists(target)) return "YuzerAda.exe açıldıktan sonra taşınmış. Yüzer Ada'dan çıkıp yeni yerinden aç, sonra yeniden dene.";
            // Yazılamayan klasör, onlarca megabayt indikten sonra değil önce anlaşılsın.
            var probe = target + ".deneme";
            await File.WriteAllBytesAsync(probe, []);
            File.Delete(probe);

            Directory.CreateDirectory(Staging);
            var file = Path.Combine(Staging, UpdateInfo.AssetName);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            limit.CancelAfter(TimeSpan.FromMinutes(15));
            using (var response = await _http.GetAsync(update.Url, HttpCompletionOption.ResponseHeadersRead, limit.Token))
            {
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync(limit.Token);
                await using var output = File.Create(file);
                var buffer = new byte[128 * 1024];
                long total = 0;
                for (int read; (read = await input.ReadAsync(buffer, limit.Token)) > 0;)
                {
                    if ((total += read) > update.Size) return "İndirilen dosya beklenenden büyük; kurulmadı.";
                    await output.WriteAsync(buffer.AsMemory(0, read), limit.Token);
                }
            }
            string hash;
            await using (var written = File.OpenRead(file)) hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(written, limit.Token));
            if (hash != update.Sha256)
            {
                File.Delete(file);
                return "İndirilen dosya doğrulanamadı; kurulmadı.";
            }
            if (!canQuit()) return "Güncelleme indirildi ama kurulmadı. Açık ekran görüntüsünü kaydedip yeniden dene.";
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = false, ArgumentList = { InstallArgument, target } })?.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return "Programın klasörüne yazılamıyor. Yüzer Ada'dan çık, YuzerAda.exe'yi Belgeler gibi kendi klasörüne taşıyıp oradan aç.";
        }
        catch (Exception e)
        {
            if (!_stop.IsCancellationRequested) Log.Error("Güncelleme kurulamadı", e);
            return "İndirilemedi. İnternet bağlantısını denetleyip yeniden dene.";
        }
        finally
        {
            _busy = false;
        }
    }

    public const string InstallArgument = "--kur";
    public const string RestartArgument = "--yeniden";

    /// <summary>İndirilen kopyada çalışır: eskisi kapandıktan sonra yerine geçer ve onu açar. Olmazsa eskisi geri konur.</summary>
    public static void Replace(string target)
    {
        // Uzun süren kopyalama, eski dosya yerindeyken yapılır; bilgisayar o sırada kapansa da program yerinde kalır.
        string old = target + ".eski", fresh = target + ".yeni";
        Exception? error = null;
        bool copied = false, moved = false;
        for (var attempt = 0; attempt < 40; attempt++)
        {
            try
            {
                if (!copied)
                {
                    File.Copy(Environment.ProcessPath!, fresh, overwrite: true);
                    copied = true;
                }
                if (!moved)
                {
                    File.Move(target, old, overwrite: true);
                    moved = true;
                }
                File.Move(fresh, target, overwrite: true);
                error = null;
                break;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                error = e; // Eski kopya ya da virüs tarayıcı dosyayı henüz bırakmadı.
                Thread.Sleep(500);
            }
        }
        if (error is not null)
        {
            Log.Error("Güncelleme yerine konamadı", error);
            try
            {
                if (moved) File.Move(old, target, overwrite: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Error("Eski sürüm geri konamadı", e);
            }
            MessageBox.Show($"Güncelleme kurulamadı; önceki sürüm açılıyor.\n\n{error.Message}", "Yüzer Ada", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = false, ArgumentList = { RestartArgument } })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            Log.Error("Güncellemeden sonra açılamadı", e);
            MessageBox.Show($"Yüzer Ada yeniden açılamadı. Dosyanın yeri:\n\n{(File.Exists(target) ? target : old)}", "Yüzer Ada", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Kurulumdan kalan dosyaları siler; kuran kopya kapanırken dosyalar kısa süre kilitli kalır.</summary>
    private static async Task CleanAsync()
    {
        string old = Environment.ProcessPath + ".eski", fresh = Environment.ProcessPath + ".yeni";
        for (var attempt = 0; attempt < 10 && (File.Exists(old) || File.Exists(fresh) || Directory.Exists(Staging)); attempt++)
        {
            await Task.Delay(2000);
            try
            {
                File.Delete(old);
                File.Delete(fresh);
                if (Directory.Exists(Staging)) Directory.Delete(Staging, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Yeniden denenecek; olmazsa sonraki açılışta silinir.
            }
        }
    }
}
