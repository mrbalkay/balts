using System.IO;
using System.Media;
using YuzerAda.Core.Sound;

namespace YuzerAda.App.Services;

internal static class MelodyPlayer
{
    private static SoundPlayer? _player;

    public static void Play()
    {
        try
        {
            _player ??= new SoundPlayer(new MemoryStream(Melody.CreateWav()));
            _player.Play();
        }
        catch (Exception e)
        {
            Log.Error("Melodi çalınamadı", e);
        }
    }

    public static void Stop() => _player?.Stop();
}
