namespace YuzerAda.Core.Sound;

/// <summary>Geri sayım bitince çalan çan sesli kısa ezgi. Dosya yerine hesaplanır; telif sorunu yoktur.</summary>
public static class Melody
{
    public const int SampleRate = 44_100;
    private const double Length = 5.2;
    private const double Peak = 26_000;

    // (saniye, frekans, şiddet): Mi majör dokuzlu üzerinde yükselen iki cümle ve kapanış akoru.
    private static readonly (double At, double Hz, double Gain)[] Notes =
    [
        (0.00, 659.26, 0.8), (0.17, 830.61, 0.8), (0.34, 987.77, 0.85), (0.51, 1318.51, 1.0), (0.51, 329.63, 0.5),
        (0.95, 1244.51, 0.7), (1.12, 987.77, 0.75),
        (1.55, 739.99, 0.8), (1.72, 987.77, 0.8), (1.89, 1108.73, 0.85), (2.06, 1479.98, 1.0), (2.06, 440.00, 0.5),
        (2.50, 1318.51, 0.8),
        (2.95, 329.63, 0.6), (2.98, 659.26, 0.6), (3.01, 830.61, 0.6), (3.04, 987.77, 0.6), (3.10, 1318.51, 0.9),
    ];

    public static byte[] CreateWav()
    {
        var mix = new double[(int)(Length * SampleRate)];
        foreach (var (at, hz, gain) in Notes)
        {
            AddBell(mix, at, hz, gain);
            AddBell(mix, at + 0.24, hz, gain * 0.16); // Hafif yankı.
        }

        var fade = SampleRate / 2;
        for (var i = 0; i < fade; i++) mix[^(i + 1)] *= (double)i / fade;
        var scale = Peak / mix.Max(Math.Abs);

        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        var bytes = mix.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8);
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SampleRate); w.Write(SampleRate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        foreach (var s in mix) w.Write((short)(s * scale));
        return stream.ToArray();
    }

    private static void AddBell(double[] mix, double at, double hz, double gain)
    {
        var start = (int)(at * SampleRate);
        for (var i = 0; start + i < mix.Length; i++)
        {
            var t = (double)i / SampleRate;
            var phase = 2 * Math.PI * hz * t;
            // Üst sesler hızlı söner; çanın parlak başlayıp yumuşamasını bu sağlar.
            var tone = Math.Sin(phase) * Math.Exp(-2.6 * t)
                + 0.30 * Math.Sin(2 * phase) * Math.Exp(-5 * t)
                + 0.12 * Math.Sin(4 * phase) * Math.Exp(-11 * t);
            mix[start + i] += gain * tone * Math.Min(1, t / 0.006);
        }
    }
}
