namespace AudioLanes.Updater;

/// <summary>Process operations, abstracted for tests.</summary>
internal interface IProcessHost
{
    /// <summary>True if the process exited (or never existed) within the timeout.</summary>
    bool WaitForExit(int processId, TimeSpan timeout);

    /// <summary>Starts the app and returns its process id, or null if it could not start.</summary>
    int? Start(string executable);

    bool IsRunning(int processId);

    void Kill(int processId);
}

internal enum InstallOutcome
{
    Installed,
    RolledBack,
    AbortedAppStillRunning,
    FailedBeforeSwap,
}

/// <summary>
/// Swap with automatic rollback:
/// 1) wait for the app to exit; 2) move current → <c>&lt;target&gt;.previous</c>;
/// 3) move staged → target; 4) start the new version and wait for its health marker;
/// 5) on any failure, restore the previous version and record the failed version.
/// The previous version is kept on disk for manual rollback.
/// </summary>
internal sealed class Installer
{
    public const string HealthFileName = "health.txt";
    public const string FailureFileName = "last-failure.txt";

    private readonly IProcessHost _processes;
    private readonly Action<TimeSpan> _sleep;
    private readonly TimeSpan _exitTimeout;
    private readonly TimeSpan _healthTimeout;

    public Installer(IProcessHost processes, Action<TimeSpan>? sleep = null, TimeSpan? exitTimeout = null, TimeSpan? healthTimeout = null)
    {
        _processes = processes;
        _sleep = sleep ?? Thread.Sleep;
        _exitTimeout = exitTimeout ?? TimeSpan.FromSeconds(60);
        _healthTimeout = healthTimeout ?? TimeSpan.FromSeconds(180); // antivirus first-run scans (e.g. CyberCapture) can take minutes
    }

    public InstallOutcome Run(InstallRequest request)
    {
        _logPath = Path.Combine(Path.GetDirectoryName(request.Work) ?? request.Work, "logs", "update.log");
        Log($"start version={request.Version} target={request.Target} source={request.Source} elevated={Environment.IsPrivilegedProcess}");
        var outcome = RunCore(request);
        Log($"end outcome={outcome}");
        return outcome;
    }

    private string? _logPath;

    /// <summary>Appends one line to logs/update.log (paths and outcomes only, no user data).</summary>
    private void Log(string message)
    {
        if (_logPath is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_logPath)!);
            File.AppendAllText(_logPath, $"[{DateTimeOffset.Now:O}] installer: {message}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private InstallOutcome RunCore(InstallRequest request)
    {
        if (!_processes.WaitForExit(request.ProcessId, _exitTimeout))
        {
            Log("app did not exit in time");
            return InstallOutcome.AbortedAppStillRunning;
        }

        var previous = request.Target + ".previous";
        var healthFile = Path.Combine(request.Work, HealthFileName);
        TryDeleteFile(healthFile);

        try
        {
            if (Directory.Exists(previous))
            {
                Directory.Delete(previous, recursive: true);
            }

            Retry(() => Directory.Move(request.Target, previous));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log($"could not move current version aside: {ex.GetType().Name}: {ex.Message}");
            RecordFailure(request);
            _processes.Start(Path.Combine(request.Target, InstallRequest.AppFileName));
            return InstallOutcome.FailedBeforeSwap;
        }

        Log("current version moved to .previous");

        try
        {
            MoveOrCopy(request.Source, request.Target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log($"could not place new version: {ex.GetType().Name}: {ex.Message}");
            Restore(request, previous);
            return InstallOutcome.RolledBack;
        }

        Log("new version in place, starting it");
        var pid = _processes.Start(Path.Combine(request.Target, InstallRequest.AppFileName));
        Log(pid is null ? "new version could not be started" : $"new version started pid={pid}");
        if (pid is not null && WaitForHealth(healthFile, request.Version, pid.Value))
        {
            return InstallOutcome.Installed;
        }

        Log("new version did not report healthy, rolling back");
        if (pid is not null && _processes.IsRunning(pid.Value))
        {
            _processes.Kill(pid.Value);
            _processes.WaitForExit(pid.Value, _exitTimeout);
        }

        Restore(request, previous);
        return InstallOutcome.RolledBack;
    }

    private bool WaitForHealth(string healthFile, string version, int pid)
    {
        var step = TimeSpan.FromMilliseconds(500);
        for (var waited = TimeSpan.Zero; waited <= _healthTimeout; waited += step)
        {
            if (File.Exists(healthFile) && string.Equals(SafeRead(healthFile), version, StringComparison.Ordinal))
            {
                return true;
            }

            if (!_processes.IsRunning(pid))
            {
                return false; // crashed on start
            }

            _sleep(step);
        }

        return false;
    }

    private void Restore(InstallRequest request, string previous)
    {
        var failed = request.Target + ".failed";
        try
        {
            if (Directory.Exists(failed))
            {
                Directory.Delete(failed, recursive: true);
            }

            if (Directory.Exists(request.Target))
            {
                Retry(() => Directory.Move(request.Target, failed));
            }

            Retry(() => Directory.Move(previous, request.Target));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Last resort: leave both folders on disk; the user can rename ".previous" manually (documented).
        }

        RecordFailure(request);
        _processes.Start(Path.Combine(request.Target, InstallRequest.AppFileName));
    }

    private static void RecordFailure(InstallRequest request)
    {
        try
        {
            File.WriteAllText(Path.Combine(request.Work, FailureFileName), request.Version);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Directory.Move only works within one volume; copy + delete otherwise.</summary>
    internal static void MoveOrCopy(string source, string destination)
    {
        if (string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(destination), StringComparison.OrdinalIgnoreCase))
        {
            Directory.Move(source, destination);
            return;
        }

        CopyDirectory(source, destination);
        Directory.Delete(source, recursive: true);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (var dir in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        }
    }

    // Antivirus scanners and Explorer briefly lock freshly closed folders.
    private void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < 20)
            {
                _sleep(TimeSpan.FromMilliseconds(1000));
            }
        }
    }

    private static string? SafeRead(string path)
    {
        try
        {
            return new FileInfo(path).Length > 64 ? null : File.ReadAllText(path).Trim();
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
