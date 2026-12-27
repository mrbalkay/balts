using System.IO;

namespace YuzerAda.App.Services;

internal static class Log
{
    private const long MaxBytes = 512 * 1024;
    private static readonly Lock Gate = new();

    public static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YuzerAda");

    public static void Error(string context, Exception e)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                var file = new FileInfo(Path.Combine(Folder, "error.log"));
                if (file.Exists && file.Length > MaxBytes) file.Delete();
                File.AppendAllText(file.FullName, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {context}: {e}\n");
            }
        }
        catch (Exception io) when (io is IOException or UnauthorizedAccessException)
        {
            // Günlük yazılamıyorsa uygulama yine de çalışmalı.
        }
    }
}
