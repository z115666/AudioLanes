using System.ComponentModel;
using System.Diagnostics;
using AudioLanes.Updater;

try
{
    var request = InstallRequest.Parse(args);
    var outcome = new Installer(new SystemProcessHost()).Run(request);
    return outcome == InstallOutcome.Installed ? 0 : 1;
}
catch (ArgumentException)
{
    // Invalid invocation: do nothing. The installer only acts on arguments it fully validated.
    return 2;
}

namespace AudioLanes.Updater
{
    internal sealed class SystemProcessHost : IProcessHost
    {
        public bool WaitForExit(int processId, TimeSpan timeout)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                return process.WaitForExit(timeout);
            }
            catch (ArgumentException)
            {
                return true; // already gone
            }
        }

        public int? Start(string executable)
        {
            try
            {
                var info = new ProcessStartInfo(executable)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(executable)!,
                };
                using var process = Process.Start(info);
                return process?.Id;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
            {
                return null;
            }
        }

        public bool IsRunning(int processId)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public void Kill(int processId)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
            {
            }
        }
    }
}
