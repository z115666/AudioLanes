using System.Collections.ObjectModel;
using AudioLanes.Core.Models;
using AudioLanes.Presentation.Mvvm;

namespace AudioLanes.Presentation.ViewModels;

/// <summary>One application row: output selector, volume and mute.</summary>
public sealed class AppSessionViewModel : ObservableObject
{
    /// <summary>Incoming OS updates are ignored this long after a user edit, so the slider does not jump back.</summary>
    internal static readonly TimeSpan UserEditGrace = TimeSpan.FromMilliseconds(1500);

    private readonly IAppActions _actions;
    private readonly TimeProvider _time;
    private AudioApp _model;
    private DeviceOption? _selectedOutput;
    private double _volume;
    private bool _isMuted;
    private bool _isActive;
    private bool _rememberChoice;
    private bool _isBusy;
    private bool _syncing;
    private DateTimeOffset _lastVolumeEdit = DateTimeOffset.MinValue;

    internal AppSessionViewModel(AudioApp model, ReadOnlyObservableCollection<DeviceOption> outputs, IAppActions actions, TimeProvider time)
    {
        _model = model;
        Outputs = outputs;
        _actions = actions;
        _time = time;
        _volume = Math.Round(model.Volume * 100);
        _isMuted = model.IsMuted;
        _isActive = model.IsActive;
    }

    public string AppKey => _model.AppKey;

    public string DisplayName => _model.DisplayName;

    /// <summary>Single letter used as avatar.</summary>
    public string Initial => string.IsNullOrEmpty(DisplayName) ? "?" : char.ToUpperInvariant(DisplayName[0]).ToString();

    public ReadOnlyObservableCollection<DeviceOption> Outputs { get; }

    internal AudioApp Model => _model;

    public bool IsActive
    {
        get => _isActive;
        private set => SetProperty(ref _isActive, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public DeviceOption? SelectedOutput
    {
        get => _selectedOutput;
        set
        {
            // ComboBox sets null transiently while its items change: ignore it.
            if (value is null || !SetProperty(ref _selectedOutput, value) || _syncing)
            {
                return;
            }

            _ = ApplyRouteAsync();
        }
    }

    /// <summary>Volume in percent (0..100) for direct slider binding.</summary>
    public double Volume
    {
        get => _volume;
        set
        {
            var clamped = Math.Clamp(Math.Round(value), 0, 100);
            if (!SetProperty(ref _volume, clamped) || _syncing)
            {
                return;
            }

            _lastVolumeEdit = _time.GetUtcNow();
            _ = RunAsync(() => _actions.SetVolumeAsync(this, (float)(clamped / 100.0)));
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            if (!SetProperty(ref _isMuted, value) || _syncing)
            {
                return;
            }

            _ = RunAsync(() => _actions.SetMuteAsync(this, value));
        }
    }

    /// <summary>When on, the choice is saved and re-applied every time the app plays audio again.</summary>
    public bool RememberChoice
    {
        get => _rememberChoice;
        set
        {
            if (!SetProperty(ref _rememberChoice, value) || _syncing)
            {
                return;
            }

            _ = ApplyRouteAsync();
        }
    }

    /// <summary>Applies an OS snapshot without echoing changes back to the OS.</summary>
    internal void Sync(AudioApp model, DeviceOption output, bool hasRule)
    {
        var nameChanged = !string.Equals(_model.DisplayName, model.DisplayName, StringComparison.Ordinal);
        _model = model;
        _syncing = true;
        try
        {
            IsActive = model.IsActive;
            if (!IsBusy)
            {
                SelectedOutput = output;
                RememberChoice = hasRule;
            }

            if (_time.GetUtcNow() - _lastVolumeEdit > UserEditGrace)
            {
                Volume = Math.Round(model.Volume * 100);
                IsMuted = model.IsMuted;
            }
        }
        finally
        {
            _syncing = false;
        }

        if (nameChanged)
        {
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(Initial));
        }
    }

    private Task ApplyRouteAsync()
    {
        var target = _selectedOutput;
        var remember = _rememberChoice && target is { IsDefaultOption: false };
        return RunAsync(() => _actions.RouteAsync(this, target?.Device, remember));
    }

    private async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>Operations a row delegates to its parent (keeps rows free of engine/threading concerns).</summary>
internal interface IAppActions
{
    Task RouteAsync(AppSessionViewModel row, AudioDevice? device, bool remember);

    Task SetVolumeAsync(AppSessionViewModel row, float volume);

    Task SetMuteAsync(AppSessionViewModel row, bool muted);
}
