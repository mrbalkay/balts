using System.Net.Http;
using YuzerAda.Core.Monitoring;

namespace YuzerAda.App.Services;

/// <summary>İzlenen sunucunun web arayüzünü bulup varsayılan tarayıcıda açar. Arama yalnızca kullanıcı tıklayınca yapılır.</summary>
internal static class WebConsole
{
    private static readonly TimeSpan SearchTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Hangi sayfanın açılacağı sorulmadan bilinmiyor; arama birkaç saniye sürebilir.</summary>
    public static bool NeedsSearch(string address) => WebAddress.Candidates(address).Count > 1;

    /// <summary>Web arayüzünü açar; yanıt veren bir sayfa yoksa false.</summary>
    public static async Task<bool> OpenAsync(string address)
    {
        var candidates = WebAddress.Candidates(address);
        var found = candidates.Count == 1 ? candidates[0] : await FindAsync(candidates);
        if (found is null) return false;
        AppLauncher.Open(found.AbsoluteUri);
        return true;
    }

    /// <summary>Yanıt aranmadan, en olası sayfayı açar.</summary>
    public static void OpenDirectly(string address)
    {
        if (WebAddress.Candidates(address) is [var first, ..]) AppLauncher.Open(first.AbsoluteUri);
    }

    /// <summary>Hepsine birden sorar, yanıt verenlerden listede en önde olanı döndürür.</summary>
    private static async Task<Uri?> FindAsync(IReadOnlyList<Uri> candidates)
    {
        if (candidates.Count == 0) return null;
        using var stop = new CancellationTokenSource(SearchTimeout);
        using var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false, // Vekil sunucunun hata sayfası sunucunun yanıtı sanılmasın.
            MaxResponseDrainSize = 0,
            // Yönetim sayfalarının sertifikası çoğunlukla kendinden imzalıdır. Burada yalnızca "sayfa var mı" diye sorulur,
            // hiçbir bilgi gönderilmez; sertifikayı asıl açılışta tarayıcı denetler.
            SslOptions = { RemoteCertificateValidationCallback = (_, _, _, _) => true },
        });
        var answers = candidates.Select(url => Task.Run(() => AnswersAsync(client, url, stop.Token))).ToArray();
        Uri? found = null;
        for (var i = 0; i < answers.Length && found is null; i++)
            if (await answers[i]) found = candidates[i];
        stop.Cancel();
        await Task.WhenAll(answers); // İstemci, süren istekler bırakılmadan kapanmasın.
        return found;
    }

    private static async Task<bool> AnswersAsync(HttpClient client, Uri url, CancellationToken ct)
    {
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            return true; // Oturum isteyen ya da hata veren sayfa da bir web arayüzüdür.
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.IO.IOException)
        {
            return false;
        }
    }
}
