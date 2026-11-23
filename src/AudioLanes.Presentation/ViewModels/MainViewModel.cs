using System.Collections.ObjectModel;
using AudioLanes.Core.Models;
using AudioLanes.Core.Routing;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.Mvvm;

namespace AudioLanes.Presentation.ViewModels;

/// <summary>Root view model: list of apps, available outputs and global actions.</summary>
public sealed class MainViewModel : ObservableObject, IAppActions
{
    private readonly RoutingEngine _engine;
    private readonly IUserPrompts _prompts;
    private readonly Strings _strings;
    private readonly TimeProvider _time;
    private readonly ObservableCollection<DeviceOption> _outputs = [];
    private readonly ObservableCollection<AppSessionViewModel> _allApps = [];
    private readonly DeviceOption _defaultOption;
    private string _searchText = string.Empty;
    private string _statusMessage;
    private bool _isRefreshing;

    public MainViewModel(RoutingEngine engine, IUserPrompts prompts, Strings strings, TimeProvider? time = null)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
        _time = time ?? TimeProvider.System;
        _statusMessage = _strings["Ready"];
        _defaultOption = new DeviceOption(null, _strings["DefaultDevice"]);
        _outputs.Add(_defaultOption);
        Outputs = new ReadOnlyObservableCollection<DeviceOption>(_outputs);
        Apps = [];
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        ResetAllCommand = new AsyncRelayCommand(ResetAllAsync, () => IsRoutingSupported);
    }

    /// <summary>Visible (filtered) rows.</summary>
    public ObservableCollection<AppSessionViewModel> Apps { get; }

    public ReadOnlyObservableCollection<DeviceOption> Outputs { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand ResetAllCommand { get; }

    public bool IsRoutingSupported => _engine.IsRoutingSupported;

    public bool ShowUnsupportedWarning => !_engine.IsRoutingSupported;

    public bool IsEmpty => Apps.Count == 0;

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                ApplyFilter();
            }
        }
    }

    /// <summary>Takes a new snapshot (off the UI thread) and reconciles the rows.</summary>
    public async Task RefreshAsync()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            RefreshResult result;
            try
            {
                result = await Task.Run(_engine.Refresh).ConfigureAwait(true);
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                StatusMessage = _strings["RefreshFailed"];
                return;
            }

            Reconcile(result);

            if (!IsRoutingSupported)
            {
                StatusMessage = _strings["NotSupported"];
            }
            else if (result.AutoRouted.Count > 0)
            {
                StatusMessage = _strings.Format("AutoRouted", string.Join(", ", result.AutoRouted.Select(NameOf)));
            }
            else if (result.UnresolvedRules.Count > 0)
            {
                StatusMessage = _strings.Format("Unresolved", string.Join(", ", result.UnresolvedRules.Select(NameOf)));
            }
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    internal void Reconcile(RefreshResult result)
    {
        ReconcileOutputs(result.Devices);

        var incoming = result.Apps.ToDictionary(a => a.AppKey, StringComparer.OrdinalIgnoreCase);
        foreach (var gone in _allApps.Where(r => !incoming.ContainsKey(r.AppKey)).ToArray())
        {
            _allApps.Remove(gone);
        }

        for (var i = 0; i < result.Apps.Count; i++)
        {
            var model = result.Apps[i];
            var row = _allApps.FirstOrDefault(r => string.Equals(r.AppKey, model.AppKey, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                row = new AppSessionViewModel(model, Outputs, this, _time);
                _allApps.Insert(Math.Min(i, _allApps.Count), row);
            }
            else
            {
                var current = _allApps.IndexOf(row);
                if (current != i && i < _allApps.Count)
                {
                    _allApps.Move(current, i);
                }
            }

            row.Sync(model, OptionFor(model.PreferredDeviceId), _engine.Rules.Find(model.AppKey) is not null);
        }

        ApplyFilter();
    }

    private void ReconcileOutputs(IReadOnlyList<AudioDevice> devices)
    {
        var systemDefault = devices.FirstOrDefault(d => d.IsDefault);
        _defaultOption.Label = systemDefault is null
            ? _strings["DefaultDevice"]
            : _strings.Format("DefaultDeviceNamed", systemDefault.Name);

        foreach (var stale in _outputs.Where(o => !o.IsDefaultOption && devices.All(d => d.Id != o.DeviceId)).ToArray())
        {
            _outputs.Remove(stale);
        }

        foreach (var device in devices)
        {
            var existing = _outputs.FirstOrDefault(o => o.DeviceId == device.Id);
            if (existing is null)
            {
                _outputs.Add(new DeviceOption(device, device.Name));
            }
            else
            {
                existing.Device = device;
                existing.Label = device.Name;
            }
        }
    }

    private DeviceOption OptionFor(string? deviceId) =>
        deviceId is null
            ? _defaultOption
            : _outputs.FirstOrDefault(o => string.Equals(o.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase)) ?? _defaultOption;

    private void ApplyFilter()
    {
        var term = _searchText.Trim();
        var visible = _allApps
            .Where(r => term.Length == 0
                || r.DisplayName.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || r.AppKey.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        for (var i = Apps.Count - 1; i >= 0; i--)
        {
            if (!visible.Contains(Apps[i]))
            {
                Apps.RemoveAt(i);
            }
        }

        for (var i = 0; i < visible.Length; i++)
        {
            var current = Apps.IndexOf(visible[i]);
            if (current < 0)
            {
                Apps.Insert(i, visible[i]);
            }
            else if (current != i)
            {
                Apps.Move(current, i);
            }
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    private string NameOf(string appKey) =>
        _allApps.FirstOrDefault(r => string.Equals(r.AppKey, appKey, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? appKey;

    private async Task ResetAllAsync()
    {
        var confirmed = await _prompts.ConfirmAsync(
            _strings["ResetTitle"], _strings["ResetMessage"], _strings["ResetConfirm"], _strings["Cancel"]).ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        var models = _allApps.Select(r => r.Model).ToArray();
        var ruleKeys = _engine.Rules.Rules.Select(r => r.AppKey).ToArray();
        try
        {
            await Task.Run(() =>
            {
                foreach (var model in models)
                {
                    _engine.Route(model, null, remember: false);
                }

                foreach (var key in ruleKeys)
                {
                    _engine.Rules.Forget(key);
                }
            }).ConfigureAwait(true);
            StatusMessage = _strings["ResetDone"];
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            StatusMessage = _strings["RefreshFailed"];
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    async Task IAppActions.RouteAsync(AppSessionViewModel row, AudioDevice? device, bool remember)
    {
        try
        {
            await Task.Run(() => _engine.Route(row.Model, device, remember)).ConfigureAwait(true);
            StatusMessage = device is null
                ? _strings.Format("RoutedDefault", row.DisplayName)
                : _strings.Format("Routed", row.DisplayName, device.Name);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            StatusMessage = _strings.Format("RouteFailed", row.DisplayName);
        }
    }

    async Task IAppActions.SetVolumeAsync(AppSessionViewModel row, float volume)
    {
        try
        {
            await Task.Run(() => _engine.SetVolume(row.Model, volume)).ConfigureAwait(true);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            StatusMessage = _strings.Format("VolumeFailed", row.DisplayName);
        }
    }

    async Task IAppActions.SetMuteAsync(AppSessionViewModel row, bool muted)
    {
        try
        {
            await Task.Run(() => _engine.SetMute(row.Model, muted)).ConfigureAwait(true);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            StatusMessage = _strings.Format("VolumeFailed", row.DisplayName);
        }
    }

    // OS audio calls fail with COM/IO/argument errors when a process exits mid-call;
    // those are expected and shown as a status message. Anything else is a bug and propagates.
    private static bool IsRecoverable(Exception ex) =>
        ex is System.Runtime.InteropServices.COMException
            or System.Runtime.InteropServices.ExternalException
            or InvalidOperationException
            or ArgumentException
            or NotSupportedException
            or IOException
            or UnauthorizedAccessException;
}
