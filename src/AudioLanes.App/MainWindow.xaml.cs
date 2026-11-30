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
    private static readonly TimeSpan MeterInterval = TimeSpan.FromMilliseconds(120);
    private DispatcherQueueTimer? _timer;
    private DispatcherQueueTimer? _meterTimer;
    private bool _exiting;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        Title = "AudioLanes";
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AudioLanes.ico"));
        ResizeForDpi(600, 700);
        Closed += (_, _) =>
        {
            _timer?.Stop();
            _meterTimer?.Stop();
        };

        // Closing the window keeps AudioLanes in the notification area (rules keep being applied).
        AppWindow.Closing += (_, e) =>
        {
            if (!_exiting && TrayAvailable && ViewModel is { CloseToTray: true })
            {
                e.Cancel = true;
                AppWindow.Hide();
            }
        };
    }

    /// <summary>Set by the app once the tray icon exists; without it, closing really exits.</summary>
    public bool TrayAvailable { get; set; }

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

        // Level meters only run while the window is visible (no CPU cost from the tray).
        _meterTimer = DispatcherQueue.CreateTimer();
        _meterTimer.Interval = MeterInterval;
        _meterTimer.IsRepeating = true;
        _meterTimer.Tick += async (_, _) =>
        {
            if (AppWindow.IsVisible)
            {
                await ViewModel.UpdatePeaksAsync();
            }
        };
        _meterTimer.Start();

        _ = ViewModel.RefreshAsync();
    }

    public void ShowFromTray()
    {
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    public void ExitApp()
    {
        _exiting = true;
        Close();
        Application.Current.Exit();
    }

    // ---- Profiles menu (built when opened, so it always reflects the saved profiles) ----

    private void OnProfilesMenuOpening(object sender, object e)
    {
        var menu = (MenuFlyout)sender;
        menu.Items.Clear();
        var text = ViewModel.Text;

        if (ViewModel.ProfileNames.Count == 0)
        {
            menu.Items.Add(new MenuFlyoutItem { Text = text["ProfilesNone"], IsEnabled = false });
        }

        for (var i = 0; i < ViewModel.ProfileNames.Count; i++)
        {
            var name = ViewModel.ProfileNames[i];
            var item = new MenuFlyoutItem { Text = name };
            if (i < MainViewModel.HotkeyProfileCount)
            {
                item.KeyboardAcceleratorTextOverride = text.Format("HotkeyHint", i + 1);
            }

            item.Click += async (_, _) => await ViewModel.ApplyProfileAsync(name);
            menu.Items.Add(item);
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        var save = new MenuFlyoutItem { Text = text["ProfileSaveCurrent"], Icon = new FontIcon { Glyph = "\uE74E" } };
        save.Click += async (_, _) => await ViewModel.SaveProfileAsync();
        menu.Items.Add(save);

        if (ViewModel.ProfileNames.Count > 0)
        {
            var delete = new MenuFlyoutSubItem { Text = text["ProfileDeleteMenu"], Icon = new FontIcon { Glyph = "\uE74D" } };
            foreach (var name in ViewModel.ProfileNames)
            {
                var item = new MenuFlyoutItem { Text = name };
                item.Click += async (_, _) => await ViewModel.DeleteProfileAsync(name);
                delete.Items.Add(item);
            }

            menu.Items.Add(delete);
        }
    }

    private async void OnStartWithWindowsClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.SetStartWithWindowsAsync(((ToggleMenuFlyoutItem)sender).IsChecked);
        Bindings.Update();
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

    public InfoBarSeverity SeverityFor(UpdateState state) => state switch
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
