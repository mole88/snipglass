using System.IO;

namespace Snipglass.Services;

public static class Log
{
    private const long MaxBytes = 1024 * 1024;

    private static readonly object Gate = new();
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Snipglass", "logs");
    private static readonly string FilePath = Path.Combine(DirectoryPath, "snipglass.log");
    private static readonly string BackupPath = Path.Combine(DirectoryPath, "snipglass.old.log");

    public static void Error(string message, Exception? exception = null)
    {
        TryWrite($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} ERROR {message}" +
                 (exception is null ? string.Empty : Environment.NewLine + exception));
    }

    private static void TryWrite(string line)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(DirectoryPath);
                RotateIfNeeded();
                File.AppendAllText(FilePath, line + Environment.NewLine);
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }

    private static void RotateIfNeeded()
    {
        var info = new FileInfo(FilePath);
        if (!info.Exists || info.Length <= MaxBytes)
        {
            return;
        }

        File.Move(FilePath, BackupPath, overwrite: true);
    }
}
