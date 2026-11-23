using AudioLanes.Core.Persistence;
using AudioLanes.Core.Routing;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.ViewModels;
using AudioLanes.Windows;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace AudioLanes.App;

public partial class App : Application
{
    private const string InstanceKey = "AudioLanes.Main";
    private MainWindow? _window;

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

        instance.Activated += (_, _) => _window?.DispatcherQueue.TryEnqueue(() => _window?.BringToFront());

        // Composition root: the only place that knows concrete implementations.
        var routing = new WindowsAudioRoutingService();

        // Probe the routing API on an MTA thread pool thread, where every later audio call runs.
        await Task.Run(() => routing.IsSupported);

        var engine = new RoutingEngine(
            new WindowsAudioDeviceService(),
            new WindowsAudioSessionService(),
            routing,
            new RuleBook(new JsonRuleStore(JsonRuleStore.DefaultPath)));

        _window = new MainWindow();
        var viewModel = new MainViewModel(engine, new DialogPrompts(_window), Strings.Current);
        _window.Initialize(viewModel);
        _window.Closed += (_, _) => routing.Dispose();
        _window.Activate();
    }
}
