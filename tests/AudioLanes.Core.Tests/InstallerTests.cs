using AudioLanes.Updater;

namespace AudioLanes.Core.Tests;

public sealed class InstallerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "audiolanes-inst-" + Guid.NewGuid().ToString("N"));
    private readonly string _target;
    private readonly string _work;
    private readonly string _source;

    public InstallerTests()
    {
        _target = Path.Combine(_root, "Programs", "AudioLanes");
        _work = Path.Combine(_root, "work");
        _source = Path.Combine(_work, "staged-0.2.0");
        Write(_target, "AudioLanes.exe", "v0.1.0");
        Write(_source, "AudioLanes.exe", "v0.2.0");
        Write(_source, "AudioLanes.Updater.exe", "installer");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private InstallRequest Request() => InstallRequest.Parse(
        ["--pid", "4242", "--source", _source, "--target", _target, "--version", "0.2.0", "--work", _work]);

    [Fact]
    public void Installs_when_the_new_version_reports_healthy()
    {
        var host = new FakeHost(onStart: () => File.WriteAllText(Path.Combine(_work, Installer.HealthFileName), "0.2.0"));

        var outcome = new Installer(host, _ => { }).Run(Request());

        Assert.Equal(InstallOutcome.Installed, outcome);
        Assert.Equal("v0.2.0", File.ReadAllText(Path.Combine(_target, "AudioLanes.exe")));
        Assert.Equal("v0.1.0", File.ReadAllText(Path.Combine(_target + ".previous", "AudioLanes.exe"))); // kept for manual rollback
        Assert.False(File.Exists(Path.Combine(_work, Installer.FailureFileName)));
    }

    [Fact]
    public void Rolls_back_when_the_new_version_crashes_on_start()
    {
        var host = new FakeHost(onStart: null, runningAfterStart: false);

        var outcome = new Installer(host, _ => { }).Run(Request());

        Assert.Equal(InstallOutcome.RolledBack, outcome);
        Assert.Equal("v0.1.0", File.ReadAllText(Path.Combine(_target, "AudioLanes.exe")));
        Assert.Equal("0.2.0", File.ReadAllText(Path.Combine(_work, Installer.FailureFileName)));
        Assert.Equal(2, host.Started.Count); // new version, then the restored one
    }

    [Fact]
    public void Rolls_back_when_the_new_version_hangs_without_health_marker()
    {
        var host = new FakeHost(onStart: null, runningAfterStart: true);

        var outcome = new Installer(host, _ => { }, healthTimeout: TimeSpan.FromSeconds(2)).Run(Request());

        Assert.Equal(InstallOutcome.RolledBack, outcome);
        Assert.Equal(1, host.Killed);
        Assert.Equal("v0.1.0", File.ReadAllText(Path.Combine(_target, "AudioLanes.exe")));
    }

    [Fact]
    public void Stale_health_marker_from_old_version_does_not_count()
    {
        File.WriteAllText(Path.Combine(_work, Installer.HealthFileName), "0.2.0"); // left over, deleted before swap
        var host = new FakeHost(onStart: () => File.WriteAllText(Path.Combine(_work, Installer.HealthFileName), "0.1.0"), runningAfterStart: false);

        Assert.Equal(InstallOutcome.RolledBack, new Installer(host, _ => { }).Run(Request()));
    }

    [Fact]
    public void Does_nothing_while_the_app_is_still_running()
    {
        var host = new FakeHost(onStart: null) { AppExits = false };

        Assert.Equal(InstallOutcome.AbortedAppStillRunning, new Installer(host, _ => { }).Run(Request()));
        Assert.Equal("v0.1.0", File.ReadAllText(Path.Combine(_target, "AudioLanes.exe")));
    }

    [Theory]
    [InlineData("relative")]
    [InlineData("outside")]
    [InlineData("missing-pid")]
    public void Rejects_invalid_arguments(string kind)
    {
        string[] args = kind switch
        {
            "relative" => ["--pid", "1", "--source", "staged", "--target", _target, "--version", "0.2.0", "--work", _work],
            "outside" => ["--pid", "1", "--source", _target, "--target", _target, "--version", "0.2.0", "--work", _work],
            _ => ["--source", _source, "--target", _target, "--version", "0.2.0", "--work", _work],
        };

        Assert.Throws<ArgumentException>(() => InstallRequest.Parse(args));
    }

    private static void Write(string dir, string name, string content)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, name), content);
    }

    private sealed class FakeHost(Action? onStart, bool runningAfterStart = true) : IProcessHost
    {
        private int _nextPid = 1000;

        public bool AppExits { get; init; } = true;

        public List<string> Started { get; } = [];

        public int Killed { get; private set; }

        public bool WaitForExit(int processId, TimeSpan timeout) => processId != 4242 || AppExits;

        public int? Start(string executable)
        {
            Started.Add(executable);
            if (Started.Count == 1)
            {
                onStart?.Invoke();
            }

            return _nextPid++;
        }

        public bool IsRunning(int processId) => runningAfterStart;

        public void Kill(int processId) => Killed++;
    }
}
