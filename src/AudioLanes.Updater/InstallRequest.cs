namespace AudioLanes.Updater;

/// <summary>Validated command line of the installer.</summary>
internal sealed record InstallRequest(int ProcessId, string Source, string Target, string Version, string Work)
{
    public const string AppFileName = "AudioLanes.exe";

    /// <summary>
    /// Parses and validates arguments. Paths must be absolute, the staged source must live inside the
    /// work directory, and the target must be an existing AudioLanes installation.
    /// </summary>
    public static InstallRequest Parse(IReadOnlyList<string> args)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Count; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || !map.TryAdd(args[i], args[i + 1]))
            {
                throw new ArgumentException("Malformed arguments.");
            }
        }

        if (args.Count % 2 != 0 || map.Count != 5)
        {
            throw new ArgumentException("Expected --pid --source --target --version --work.");
        }

        if (!int.TryParse(Get(map, "--pid"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var pid) || pid <= 0)
        {
            throw new ArgumentException("Invalid --pid.");
        }

        var work = FullPath(Get(map, "--work"));
        var source = FullPath(Get(map, "--source"));
        var target = FullPath(Get(map, "--target"));
        var version = Get(map, "--version");

        if (!IsInside(source, work))
        {
            throw new ArgumentException("--source must be inside --work.");
        }

        if (IsInside(work, target) || IsInside(target, work))
        {
            throw new ArgumentException("--target and --work must not overlap.");
        }

        if (!File.Exists(Path.Combine(target, AppFileName)) || !File.Exists(Path.Combine(source, AppFileName)))
        {
            throw new ArgumentException("Source and target must contain AudioLanes.exe.");
        }

        if (version.Length is 0 or > 32 || !version.All(c => char.IsAsciiDigit(c) || c == '.'))
        {
            throw new ArgumentException("Invalid --version.");
        }

        return new InstallRequest(pid, source, target, version, work);
    }

    private static string Get(Dictionary<string, string> map, string key) =>
        map.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException($"Missing {key}.");

    private static string FullPath(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("Paths must be absolute.");
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    internal static bool IsInside(string path, string root) =>
        path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
