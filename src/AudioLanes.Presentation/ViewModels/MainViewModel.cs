using System.Collections.ObjectModel;
using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Profiles;
using AudioLanes.Core.Routing;
using AudioLanes.Core.Settings;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.Mvvm;

namespace AudioLanes.Presentation.ViewModels;

/// <summary>Root view model: apps, available outputs/microphones, profiles, settings and global actions.</summary>
public sealed class MainViewModel : ObservableObject, IAppActions
{
    /// <summary>Profiles reachable with Ctrl+Alt+1..9.</summary>
    public const int HotkeyProfileCount = 9;

    private readonly RoutingEngine _engine;
    private readonly IUserPrompts _prompts;
    private readonly Strings _strings;
    private readonly TimeProvider _time;
    private readonly JsonProfileStore? _profileStore;
    private readonly JsonSettingsStore? _settingsStore;
    private readonly IStartupService? _startup;
    private readonly ObservableCollection<DeviceOption> _outputs = [];
    private readonly ObservableCollection<DeviceOption> _inputs = [];
    private readonly ObservableCollection<AppSessionViewModel> _allApps = [];
    private readonly DeviceOption _defaultOutput;
    private readonly DeviceOption _defaultInput;
    private List<Profile> _profiles = [];
    private AppSettings _settings = new();
    private string _searchText = string.Empty;
    private string _statusMessage;
    private bool _isRefreshing;
    private bool _isMetering;

    public MainViewModel(
        RoutingEngine engine,
        IUserPrompts prompts,
        Strings strings,
        TimeProvider? time = null,
        JsonProfileStore? profileStore = null,
        JsonSettingsStore? settingsStore = null,
        IStartupService? startup = null)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
        _time = time ?? TimeProvider.System;
        _profileStore = profileStore;
        _settingsStore = settingsStore;
        _startup = startup;
        _statusMessage = _strings["Ready"];
        _defaultOutput = new DeviceOption(null, _strings["DefaultDevice"]);
        _defaultInput = new DeviceOption(null, _strings["DefaultInput"]);
        _outputs.Add(_defaultOutput);
        _inputs.Add(_defaultInput);
        Outputs = new ReadOnlyObservableCollection<DeviceOption>(_outputs);
        Inputs = new ReadOnlyObservableCollection<DeviceOption>(_inputs);
        Apps = [];
        ProfileNames = [];
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        ResetAllCommand = new AsyncRelayCommand(ResetAllAsync, () => IsRoutingSupported);
        SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync, () => IsRoutingSupported);

        _profiles = _profileStore?.Load().ToList() ?? [];
        RefreshProfileNames();
        _settings = _settingsStore?.Load() ?? new AppSettings();
    }

    /// <summary>Visible (filtered) rows.</summary>
    public ObservableCollection<AppSessionViewModel> Apps { get; }

    public ReadOnlyObservableCollection<DeviceOption> Outputs { get; }

    public ReadOnlyObservableCollection<DeviceOption> Inputs { get; }

    /// <summary>Saved profile names, in hotkey order (Ctrl+Alt+1 is the first).</summary>
    public ObservableCollection<string> ProfileNames { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand ResetAllCommand { get; }

    public AsyncRelayCommand SaveProfileCommand { get; }

    public bool IsRoutingSupported => _engine.IsRoutingSupported;

    public bool ShowUnsupportedWarning => !_engine.IsRoutingSupported;

    public bool IsEmpty => Apps.Count == 0;

    public bool HasProfiles => ProfileNames.Count > 0;

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public Strings Text => _strings;

    /// <summary>Shows a status message coming from the shell (tray, hotkeys).</summary>
    public void ShowStatus(string key) => StatusMessage = _strings[key];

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

    // ---------------- Settings ----------------

    public bool CloseToTray
    {
        get => _settings.CloseToTray;
        set
        {
            if (_settings.CloseToTray != value)
            {
                SaveSettings(_settings with { CloseToTray = value });
            }
        }
    }

    public bool ShowLevelMeters
    {
        get => _settings.ShowLevelMeters;
        set
        {
            if (_settings.ShowLevelMeters == value)
            {
                return;
            }

            SaveSettings(_settings with { ShowLevelMeters = value });
            if (!value)
            {
                foreach (var row in _allApps)
                {
                    row.SetPeak(0);
                }
            }
        }
    }

    public bool StartWithWindows => _startup?.IsEnabled ?? _settings.StartWithWindows;

    public async Task SetStartWithWindowsAsync(bool enabled)
    {
        var effective = enabled;
        if (_startup is not null)
        {
            try
            {
                effective = await _startup.SetEnabledAsync(enabled).ConfigureAwait(true);
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                effective = _startup.IsEnabled;
            }

            if (effective != enabled)
            {
                StatusMessage = _strings["StartupFailed"];
            }
        }

        SaveSettings(_settings with { StartWithWindows = effective });
        OnPropertyChanged(nameof(StartWithWindows));
    }

    private void SaveSettings(AppSettings settings)
    {
        _settings = settings;
        try
        {
            _settingsStore?.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = _strings["SettingsSaveFailed"];
        }

        OnPropertyChanged(nameof(CloseToTray));
        OnPropertyChanged(nameof(ShowLevelMeters));
    }

    // ---------------- Refresh ----------------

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

    /// <summary>Updates the live level meters (call often, only while the window is visible).</summary>
    public async Task UpdatePeaksAsync()
    {
        if (_isMetering || !ShowLevelMeters || _allApps.Count == 0)
        {
            return;
        }

        _isMetering = true;
        try
        {
            var models = _allApps.Select(r => r.Model).ToArray();
            IReadOnlyDictionary<string, float> peaks;
            try
            {
                peaks = await Task.Run(() => _engine.GetPeaks(models)).ConfigureAwait(true);
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                return;
            }

            foreach (var row in _allApps)
            {
                row.SetPeak(peaks.TryGetValue(row.AppKey, out var level) ? level : 0f);
            }
        }
        finally
        {
            _isMetering = false;
        }
    }

    internal void Reconcile(RefreshResult result)
    {
        ReconcileDevices(_outputs, _defaultOutput, result.Devices, "DefaultDevice", "DefaultDeviceNamed");
        ReconcileDevices(_inputs, _defaultInput, result.Inputs, "DefaultInput", "DefaultInputNamed");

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
                row = new AppSessionViewModel(model, Outputs, Inputs, this, _time);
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

            var hasRule = _engine.Rules.Find(model.AppKey, AudioFlow.Output) is not null
                || _engine.Rules.Find(model.AppKey, AudioFlow.Input) is not null;
            row.Sync(
                model,
                OptionFor(_outputs, _defaultOutput, model.PreferredDeviceId),
                OptionFor(_inputs, _defaultInput, model.PreferredInputDeviceId),
                hasRule);
        }

        ApplyFilter();
    }

    private void ReconcileDevices(
        ObservableCollection<DeviceOption> options,
        DeviceOption defaultOption,
        IReadOnlyList<AudioDevice> devices,
        string defaultKey,
        string defaultNamedKey)
    {
        var systemDefault = devices.FirstOrDefault(d => d.IsDefault);
        defaultOption.Label = systemDefault is null
            ? _strings[defaultKey]
            : _strings.Format(defaultNamedKey, systemDefault.Name);

        foreach (var stale in options.Where(o => !o.IsDefaultOption && devices.All(d => d.Id != o.DeviceId)).ToArray())
        {
            options.Remove(stale);
        }

        foreach (var device in devices)
        {
            var existing = options.FirstOrDefault(o => o.DeviceId == device.Id);
            if (existing is null)
            {
                options.Add(new DeviceOption(device, device.Name));
            }
            else
            {
                existing.Device = device;
                existing.Label = device.Name;
            }
        }
    }

    private static DeviceOption OptionFor(ObservableCollection<DeviceOption> options, DeviceOption defaultOption, string? deviceId) =>
        deviceId is null
            ? defaultOption
            : options.FirstOrDefault(o => string.Equals(o.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase)) ?? defaultOption;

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

    // ---------------- Profiles ----------------

    /// <summary>Saves the current remembered rules as a profile (asks for the name).</summary>
    public async Task SaveProfileAsync()
    {
        var name = await _prompts.PromptTextAsync(
            _strings["ProfileSaveTitle"], _strings["ProfileSaveMessage"], string.Empty, _strings["Save"], _strings["Cancel"]).ConfigureAwait(true);
        if (name is null)
        {
            return;
        }

        name = name.Trim();
        if (!JsonProfileStore.IsValidName(name))
        {
            StatusMessage = _strings["ProfileInvalidName"];
            return;
        }

        var existing = _profiles.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing < 0 && _profiles.Count >= JsonProfileStore.MaxProfiles)
        {
            StatusMessage = _strings.Format("ProfileLimit", JsonProfileStore.MaxProfiles);
            return;
        }

        var profile = new Profile(name, _engine.Rules.Rules);
        if (existing >= 0)
        {
            _profiles[existing] = profile;
        }
        else
        {
            _profiles.Add(profile);
        }

        PersistProfiles();
        StatusMessage = _strings.Format("ProfileSaved", name, profile.Rules.Count);
    }

    public async Task ApplyProfileAsync(string name)
    {
        var profile = _profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (profile is null || !IsRoutingSupported)
        {
            return;
        }

        var running = _allApps.Select(r => r.Model).ToArray();
        try
        {
            await Task.Run(() => _engine.ApplyRules(profile.Rules, running)).ConfigureAwait(true);
            StatusMessage = _strings.Format("ProfileApplied", profile.Name);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            StatusMessage = _strings["RefreshFailed"];
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    /// <summary>Applies the profile bound to Ctrl+Alt+<paramref name="number"/> (1-based).</summary>
    public Task ApplyProfileByNumberAsync(int number) =>
        number >= 1 && number <= ProfileNames.Count ? ApplyProfileAsync(ProfileNames[number - 1]) : Task.CompletedTask;

    public async Task DeleteProfileAsync(string name)
    {
        var confirmed = await _prompts.ConfirmAsync(
            _strings["ProfileDeleteTitle"], _strings.Format("ProfileDeleteMessage", name), _strings["Delete"], _strings["Cancel"]).ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        if (_profiles.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            PersistProfiles();
            StatusMessage = _strings.Format("ProfileDeleted", name);
        }
    }

    private void PersistProfiles()
    {
        try
        {
            _profileStore?.Save(_profiles);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusMessage = _strings["SettingsSaveFailed"];
        }

        RefreshProfileNames();
    }

    private void RefreshProfileNames()
    {
        ProfileNames.Clear();
        foreach (var profile in _profiles)
        {
            ProfileNames.Add(profile.Name);
        }

        OnPropertyChanged(nameof(HasProfiles));
    }

    // ---------------- Global actions ----------------

    private async Task ResetAllAsync()
    {
        var confirmed = await _prompts.ConfirmAsync(
            _strings["ResetTitle"], _strings["ResetMessage"], _strings["ResetConfirm"], _strings["Cancel"]).ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        var models = _allApps.Select(r => r.Model).ToArray();
        try
        {
            await Task.Run(() => _engine.ApplyRules([], models)).ConfigureAwait(true);
            await Task.Run(() =>
            {
                foreach (var model in models)
                {
                    if (model.HasOutput)
                    {
                        _engine.Route(model, null, remember: false, AudioFlow.Output);
                    }

                    if (model.HasInput)
                    {
                        _engine.Route(model, null, remember: false, AudioFlow.Input);
                    }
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

    async Task IAppActions.RouteAsync(AppSessionViewModel row, AudioDevice? device, bool remember, AudioFlow flow)
    {
        try
        {
            await Task.Run(() => _engine.Route(row.Model, device, remember, flow)).ConfigureAwait(true);
            StatusMessage = device is null
                ? _strings.Format(flow == AudioFlow.Input ? "RoutedInputDefault" : "RoutedDefault", row.DisplayName)
                : _strings.Format(flow == AudioFlow.Input ? "RoutedInput" : "Routed", row.DisplayName, device.Name);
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
