using AudioLanes.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.ApplicationModel.Resources;

namespace AudioLanes.App;

/// <summary>One application card. Switches between a single-line and a stacked layout by its own width.</summary>
public sealed partial class AppRowControl : UserControl
{
    /// <summary>Below this width the card stacks the selector and the volume under the name.</summary>
    internal const double NarrowBreakpoint = 640;

    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(AppSessionViewModel), typeof(AppRowControl), new PropertyMetadata(null));

    private static readonly ResourceLoader Resources = new();
    private bool? _isNarrow;

    public AppRowControl()
    {
        InitializeComponent();
    }

    public AppSessionViewModel ViewModel
    {
        get => (AppSessionViewModel)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    // ---- x:Bind functions (pure, evaluated by the compiled bindings) ----

    public string MuteGlyph(bool isMuted) => isMuted ? "" : "";

    public bool IsRoutingEnabled(bool isBusy) => !isBusy;

    public string OutputLabel(string appName) => Format("OutputLabel", appName);

    public string MuteLabel(string appName) => Format("MuteLabel", appName);

    public string VolumeLabel(string appName) => Format("VolumeLabel", appName);

    public string InputLabel(string appName) => Format("InputLabel", appName);

    private static string Format(string key, string appName)
    {
        var pattern = Resources.GetString(key);
        return string.IsNullOrEmpty(pattern)
            ? appName
            : string.Format(System.Globalization.CultureInfo.CurrentCulture, pattern, appName);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < NarrowBreakpoint;
        if (narrow == _isNarrow)
        {
            return;
        }

        _isNarrow = narrow;
        VisualStateManager.GoToState(this, narrow ? "Narrow" : "Wide", useTransitions: false);
    }

    private void OnInputSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        if (InputSelector.SelectedItem is DeviceOption option)
        {
            if (!ReferenceEquals(option, vm.SelectedInput))
            {
                vm.SelectedInput = option;
            }

            return;
        }

        if (vm.SelectedInput is { } current)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (InputSelector.SelectedItem is null && vm.Inputs.Contains(current))
                {
                    InputSelector.SelectedItem = current;
                }
            });
        }
    }

    private void OnOutputSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        // One-way binding + explicit write-back avoids an object→DeviceOption converter.
        if (OutputSelector.SelectedItem is DeviceOption option)
        {
            if (!ReferenceEquals(option, vm.SelectedOutput))
            {
                vm.SelectedOutput = option;
            }

            return;
        }

        // The ComboBox clears its selection when the shared device list changes
        // (a device is plugged/unplugged): restore what the view model says.
        if (vm.SelectedOutput is { } current)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (OutputSelector.SelectedItem is null && vm.Outputs.Contains(current))
                {
                    OutputSelector.SelectedItem = current;
                }
            });
        }
    }
}
