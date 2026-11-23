namespace AudioLanes.Core.Updates;

/// <summary>
/// Hand-shake files shared with the installer:
/// <c>health.txt</c> — written by a freshly started app with its version (installer waits for it);
/// <c>last-failure.txt</c> — written by the installer after an automatic rollback.
/// </summary>
public static class UpdateHealth
{
    public const string HealthFileName = "health.txt";
    public const string FailureFileName = "last-failure.txt";

    public static string DefaultWorkDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLanes", "updates");

    public static void MarkStarted(string workDirectory, SemVersion version)
    {
        try
        {
            Directory.CreateDirectory(workDirectory);
            File.WriteAllText(Path.Combine(workDirectory, HealthFileName), version.ToString());
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Returns and clears the version that failed to start, if an automatic rollback happened.</summary>
    public static string? TakeFailure(string workDirectory)
    {
        var path = Path.Combine(workDirectory, FailureFileName);
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 64)
            {
                return null;
            }

            var text = File.ReadAllText(path).Trim();
            File.Delete(path);
            return SemVersion.TryParse(text, out var v) ? v.ToString() : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
