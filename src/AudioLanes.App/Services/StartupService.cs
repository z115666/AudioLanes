using AudioLanes.Core.Abstractions;

namespace AudioLanes.App;

#if STORE_BUILD
/// <summary>Microsoft Store build: uses the packaged StartupTask declared in Package.appxmanifest.</summary>
internal sealed class StartupService : IStartupService
{
    private const string TaskId = "AudioLanesStartup";
    private bool _enabled;

    public bool IsEnabled => _enabled;

    public async Task InitializeAsync()
    {
        var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
        _enabled = task.State is global::Windows.ApplicationModel.StartupTaskState.Enabled
            or global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
    }

    public async Task<bool> SetEnabledAsync(bool enabled)
    {
        var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
        if (enabled)
        {
            var state = await task.RequestEnableAsync();
            _enabled = state is global::Windows.ApplicationModel.StartupTaskState.Enabled
                or global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
        }
        else
        {
            task.Disable();
            _enabled = false;
        }

        return _enabled;
    }
}
#else
/// <summary>
/// Installer/portable build: per-user Run key (HKCU, no admin rights). The value is the quoted
/// path of this executable plus <c>--minimized</c>; nothing user-supplied is ever written.
/// </summary>
internal sealed class StartupService : IStartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "AudioLanes";

    private static string Command => $"\"{Environment.ProcessPath}\" {App.MinimizedArgument}";

    public bool IsEnabled
    {
        get
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
            return string.Equals(key?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public Task InitializeAsync()
    {
        // Keep the entry pointing to the current location (the app may have been moved or updated).
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key?.GetValue(ValueName) is string current && !string.Equals(current, Command, StringComparison.OrdinalIgnoreCase))
        {
            key.SetValue(ValueName, Command);
        }

        return Task.CompletedTask;
    }

    public Task<bool> SetEnabledAsync(bool enabled)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
        {
            key.SetValue(ValueName, Command);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        return Task.FromResult(IsEnabled);
    }
}
#endif
