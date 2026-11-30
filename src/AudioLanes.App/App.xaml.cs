using AudioLanes.Core.Persistence;
using AudioLanes.Core.Profiles;
using AudioLanes.Core.Routing;
using AudioLanes.Core.Settings;
using AudioLanes.Core.Updates;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.ViewModels;
using AudioLanes.Windows;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace AudioLanes.App;

public partial class App : Application
{
    /// <summary>Command-line switch used by the start-with-Windows entry: start hidden in the tray.</summary>
    public const string MinimizedArgument = "--minimized";

    private const string InstanceKey = "AudioLanes.Main";
    private MainWindow? _window;
    private TrayIcon? _tray;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => CrashLog.Write(e.Exception);
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Single instance: a second launch just brings the existing window forward.
        var instance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (!instance.IsCurrent)
        {
            await instance.RedirectActivationToAsync(AppInstance.GetCurrent().GetActivatedEventArgs());
            Exit();
            return;
        }

        instance.Activated += (_, _) => _window?.DispatcherQueue.TryEnqueue(() => _window?.ShowFromTray());

        // Composition root: the only place that knows concrete implementations.
        var routing = new WindowsAudioRoutingService();

        // Probe the routing API on an MTA thread pool thread, where every later audio call runs.
        var supported = await Task.Run(() => routing.IsSupported);
        CrashLog.WriteDiagnostics($"routingSupported={supported} {routing.Diagnostics}");

        var engine = new RoutingEngine(
            new WindowsAudioDeviceService(),
            new WindowsAudioSessionService(),
            routing,
            new RuleBook(new JsonRuleStore(JsonRuleStore.DefaultPath)));

        var startup = new StartupService();
        try
        {
            await startup.InitializeAsync();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or System.Runtime.InteropServices.COMException)
        {
            CrashLog.Write(ex);
        }

        _window = new MainWindow();
        var strings = Strings.Current;
        var viewModel = new MainViewModel(
            engine,
            new DialogPrompts(_window),
            strings,
            profileStore: new JsonProfileStore(JsonProfileStore.DefaultPath),
            settingsStore: new JsonSettingsStore(JsonSettingsStore.DefaultPath),
            startup: startup);

        var updateService = UpdateComposition.Create();
        var failedVersion = UpdateHealth.TakeFailure(UpdateHealth.DefaultWorkDirectory);
        var updates = new UpdateViewModel(updateService, new AppLifetime(_window.DispatcherQueue), strings, failedVersion, CrashLog.WriteUpdate);

        _window.Initialize(viewModel, updates);
        _window.Closed += (_, _) =>
        {
            _tray?.Dispose();
            routing.Dispose();
        };

        CreateTray(viewModel, strings);

        if (!StartedMinimized())
        {
            _window.Activate();
        }

        // Tell a waiting installer that this version started correctly (enables automatic rollback otherwise).
        UpdateHealth.MarkStarted(UpdateHealth.DefaultWorkDirectory, updateService.CurrentVersion);

        // One silent check per launch, after the UI is up.
        await Task.Delay(TimeSpan.FromSeconds(5));
        await updates.CheckOnStartupAsync();
    }

    private void CreateTray(MainViewModel vm, Strings strings)
    {
        try
        {
            _tray = new TrayIcon(
                Path.Combine(AppContext.BaseDirectory, "Assets", "AudioLanes.ico"),
                strings["TrayTooltip"],
                onOpen: () => _window?.ShowFromTray(),
                menu: () => BuildTrayMenu(vm, strings),
                onHotkey: number => _ = vm.ApplyProfileByNumberAsync(number));

            if (_tray.RegisterHotkeys(MainViewModel.HotkeyProfileCount) < MainViewModel.HotkeyProfileCount)
            {
                vm.ShowStatus("HotkeysUnavailable");
            }
        }
        catch (InvalidOperationException ex)
        {
            // No tray (e.g. restricted shell): the app still works as a normal window.
            CrashLog.Write(ex);
            _tray = null;
        }

        _window!.TrayAvailable = _tray is not null;
    }

    private IReadOnlyList<TrayIcon.MenuItem> BuildTrayMenu(MainViewModel vm, Strings strings)
    {
        var items = new List<TrayIcon.MenuItem>
        {
            new(strings["TrayOpen"], () => _window?.ShowFromTray()),
            new(string.Empty, null, IsSeparator: true),
            new(strings["TrayProfiles"], null, IsEnabled: false),
        };

        if (vm.ProfileNames.Count == 0)
        {
            items.Add(new("   " + strings["ProfilesNone"], null, IsEnabled: false));
        }

        for (var i = 0; i < vm.ProfileNames.Count; i++)
        {
            var name = vm.ProfileNames[i];
            var hint = i < MainViewModel.HotkeyProfileCount ? "\t" + strings.Format("HotkeyHint", i + 1) : string.Empty;
            items.Add(new("   " + name + hint, () => _ = vm.ApplyProfileAsync(name)));
        }

        items.Add(new(string.Empty, null, IsSeparator: true));
        items.Add(new(strings["TrayExit"], () => _window?.ExitApp()));
        return items;
    }

    private static bool StartedMinimized()
    {
        if (Environment.GetCommandLineArgs().Contains(MinimizedArgument, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            return AppInstance.GetCurrent().GetActivatedEventArgs().Kind == ExtendedActivationKind.StartupTask;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return false;
        }
    }
}
