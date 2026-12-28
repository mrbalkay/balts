namespace YuzerAda.Core.Sound;

/// <summary>Geri sayım bitince çalan bir saniyelik çan sesi. Dosya yerine hesaplanır; telif sorunu yoktur.</summary>
public static class Melody
{
    public const int SampleRate = 44_100;
    private const double Length = 1.1;
    private const double Peak = 26_000;

    // (saniye, frekans, şiddet): kısa yükselen iki vuruş, "ding-ding".
    private static readonly (double At, double Hz, double Gain)[] Notes =
    [
        (0.00, 987.77, 0.8), (0.13, 1318.51, 1.0), (0.13, 659.26, 0.35),
    ];

    public static byte[] CreateWav()
    {
        var mix = new double[(int)(Length * SampleRate)];
        foreach (var (at, hz, gain) in Notes)
        {
            AddBell(mix, at, hz, gain);
            AddBell(mix, at + 0.2, hz, gain * 0.12); // Hafif yankı.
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
            var tone = Math.Sin(phase) * Math.Exp(-5 * t)
                + 0.30 * Math.Sin(2 * phase) * Math.Exp(-8 * t)
                + 0.12 * Math.Sin(4 * phase) * Math.Exp(-11 * t);
            mix[start + i] += gain * tone * Math.Min(1, t / 0.006);
        }
    }
}
