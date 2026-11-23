using AudioLanes.Core.Models;
using AudioLanes.Presentation.Mvvm;

namespace AudioLanes.Presentation.ViewModels;

/// <summary>An entry of the output selector. <see cref="Device"/> null means "follow the system default".</summary>
public sealed class DeviceOption : ObservableObject
{
    private string _label;
    private AudioDevice? _device;

    public DeviceOption(AudioDevice? device, string label)
    {
        _device = device;
        _label = label;
    }

    public AudioDevice? Device
    {
        get => _device;
        internal set => SetProperty(ref _device, value);
    }

    public string? DeviceId => _device?.Id;

    public bool IsDefaultOption => _device is null;

    public string Label
    {
        get => _label;
        internal set => SetProperty(ref _label, value);
    }

    public override string ToString() => Label;
}
