using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace YuzerAda.App.Capture;

/// <summary>Görüntüdeki yazıyı Windows'un kendi tanıyıcısıyla okur; hiçbir şey internete gönderilmez.</summary>
public static class TextReader
{
    private const double Enlarge = 2; // Ekran yazısı küçüktür; büyütülünce daha doğru okunur.

    /// <summary>Türkçe varsa o, yoksa kullanıcının dili; hiçbiri kurulu değilse null.</summary>
    private static OcrEngine? Engine() =>
        OcrEngine.TryCreateFromLanguage(new Language("tr")) ?? OcrEngine.TryCreateFromUserProfileLanguages()
        ?? (OcrEngine.AvailableRecognizerLanguages is { Count: > 0 } any ? OcrEngine.TryCreateFromLanguage(any[0]) : null);

    /// <returns>Yazı yoksa boş metin; tanıma dili kurulu değilse null. IsTurkish: Türkçe harfler doğru okunur.</returns>
    public static async Task<(string? Text, bool IsTurkish)> ReadAsync(BitmapSource image)
    {
        if (Engine() is not { } engine) return (null, false);
        var longest = Math.Max(image.PixelWidth, image.PixelHeight);
        var scale = Math.Min(Enlarge, (double)OcrEngine.MaxImageDimension / longest);
        BitmapSource source = new FormatConvertedBitmap(new TransformedBitmap(image, new ScaleTransform(scale, scale)), PixelFormats.Pbgra32, null, 0);
        var pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
        source.CopyPixels(pixels, source.PixelWidth * 4, 0);
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8, source.PixelWidth, source.PixelHeight, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(bitmap);
        return (string.Join(Environment.NewLine, result.Lines.Select(l => l.Text)), engine.RecognizerLanguage.LanguageTag.StartsWith("tr", StringComparison.OrdinalIgnoreCase));
    }
}
