using System.Globalization;

namespace AudioLanes.App;

/// <summary>
/// Writes unhandled exceptions to %LOCALAPPDATA%\AudioLanes\logs\crash.log.
/// Only exception type, message and stack trace: no user data. Rotates at 512 KB.
/// </summary>
internal static class CrashLog
{
    private const long MaxBytes = 512 * 1024;

    public static void Write(Exception? exception)
    {
        if (exception is null)
        {
            return;
        }

        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLanes", "logs");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "crash.log");
            if (File.Exists(file) && new FileInfo(file).Length > MaxBytes)
            {
                File.Move(file, file + ".old", overwrite: true);
            }

            var entry = string.Create(CultureInfo.InvariantCulture, $"[{DateTimeOffset.Now:O}] {exception.GetType().FullName}: {exception.Message}{Environment.NewLine}{exception.StackTrace}{Environment.NewLine}{Environment.NewLine}");
            File.AppendAllText(file, entry);
        }
        catch (IOException)
        {
            // Logging must never crash the app.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
