using AudioLanes.Presentation.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;

namespace AudioLanes.App;

public sealed partial class MainWindow : Window
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1500);
    private DispatcherQueueTimer? _timer;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        Title = "AudioLanes";
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AudioLanes.ico"));
        ResizeForDpi(560, 680);
        Closed += (_, _) => _timer?.Stop();
    }

    public MainViewModel ViewModel { get; private set; } = null!;

    public UpdateViewModel Updates { get; private set; } = null!;

    public void Initialize(MainViewModel viewModel, UpdateViewModel updates)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        Updates = updates ?? throw new ArgumentNullException(nameof(updates));
        Bindings.Update();

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = PollInterval;
        _timer.IsRepeating = true;
        _timer.Tick += async (_, _) => await ViewModel.RefreshAsync();
        _timer.Start();
        _ = ViewModel.RefreshAsync();
    }

    public void BringToFront()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    private void ResizeForDpi(int width, int height)
    {
        var scale = Content?.XamlRoot?.RasterizationScale ?? GetDpiScale();
        AppWindow.Resize(new SizeInt32((int)(width * scale), (int)(height * scale)));
    }

    private double GetDpiScale()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var dpi = NativeWindowMethods.GetDpiForWindow(hwnd);
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    // ---- x:Bind functions for the update banner ----

    public static InfoBarSeverity SeverityFor(UpdateState state) => state switch
    {
        UpdateState.Failed => InfoBarSeverity.Error,
        UpdateState.UpToDate => InfoBarSeverity.Success,
        _ => InfoBarSeverity.Informational,
    };

    private void OnUpdateBannerClosed(InfoBar sender, InfoBarClosedEventArgs args) => Updates.Dismiss();

    private async void OnOpenSoundSettings(object sender, RoutedEventArgs e)
    {
        // Fixed, well-known URI: no user input is ever passed to the launcher.
        _ = await global::Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:apps-volume"));
    }
}

internal static partial class NativeWindowMethods
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    internal static partial uint GetDpiForWindow(IntPtr hwnd);
}
