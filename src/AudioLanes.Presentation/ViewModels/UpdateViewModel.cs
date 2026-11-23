using AudioLanes.Core.Updates;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.Mvvm;

namespace AudioLanes.Presentation.ViewModels;

public enum UpdateState
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Installing,
    Failed,
}

/// <summary>Check → offer → one-click download, verify, install and restart.</summary>
public sealed class UpdateViewModel : ObservableObject
{
    private readonly IUpdateService _updates;
    private readonly IAppLifetime _lifetime;
    private readonly Strings _strings;
    private readonly Action<string>? _log;
    private UpdateInfo? _available;
    private UpdateState _state = UpdateState.Idle;
    private double _progress;
    private string _message = string.Empty;

    public UpdateViewModel(IUpdateService updates, IAppLifetime lifetime, Strings strings, string? failedVersion = null, Action<string>? log = null)
    {
        _log = log;
        _updates = updates ?? throw new ArgumentNullException(nameof(updates));
        _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
        CheckCommand = new AsyncRelayCommand(() => CheckAsync(userInitiated: true), () => IsConfigured && !IsBusy);
        InstallCommand = new AsyncRelayCommand(InstallAsync, () => _state == UpdateState.Available);

        if (failedVersion is not null)
        {
            State = UpdateState.Failed;
            Message = _strings.Format("UpdateRolledBack", failedVersion);
        }
    }

    public AsyncRelayCommand CheckCommand { get; }

    public AsyncRelayCommand InstallCommand { get; }

    public bool IsConfigured => _updates.IsConfigured;

    public string CurrentVersionText => _strings.Format("VersionLabel", _updates.CurrentVersion);

    public UpdateState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(IsBannerVisible));
                OnPropertyChanged(nameof(IsInstallVisible));
                OnPropertyChanged(nameof(IsProgressVisible));
                CheckCommand.RaiseCanExecuteChanged();
                InstallCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsBusy => _state is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;

    /// <summary>Banner shown for: available, downloading/installing, failures and manual "up to date".</summary>
    public bool IsBannerVisible => _state is not (UpdateState.Idle or UpdateState.Checking);

    public bool IsInstallVisible => _state == UpdateState.Available;

    public bool IsProgressVisible => _state is UpdateState.Downloading or UpdateState.Installing;

    /// <summary>0..100.</summary>
    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    public string Message
    {
        get => _message;
        private set => SetProperty(ref _message, value);
    }

    /// <summary>Release notes as plain text (Markdown headings and list markers removed).</summary>
    public string? ReleaseNotes => _available is null ? null : PlainText(_available.Notes);

    internal static string PlainText(string markdown)
    {
        var lines = markdown.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n')
            .Select(l => l.TrimEnd())
            .Select(l => l.TrimStart('#').TrimStart())
            .Select(l => l.StartsWith("- ", StringComparison.Ordinal) ? "• " + l[2..] : l)
            .Select(l => l.Replace("`", string.Empty, StringComparison.Ordinal).Replace("**", string.Empty, StringComparison.Ordinal));
        return string.Join('\n', lines).Trim();
    }

    /// <summary>Silent check at start-up: failures are not shown, only an available update.</summary>
    public Task CheckOnStartupAsync() => IsConfigured ? CheckAsync(userInitiated: false) : Task.CompletedTask;

    /// <summary>Hides the banner; the update can be found again from the menu.</summary>
    public void Dismiss()
    {
        if (!IsBusy)
        {
            State = UpdateState.Idle;
        }
    }

    private async Task CheckAsync(bool userInitiated)
    {
        if (IsBusy)
        {
            return;
        }

        State = UpdateState.Checking;
        try
        {
            _available = await _updates.CheckAsync(CancellationToken.None).ConfigureAwait(true);
            OnPropertyChanged(nameof(ReleaseNotes));
            if (_available is not null)
            {
                Message = _strings.Format("UpdateAvailable", _available.Version);
                State = UpdateState.Available;
            }
            else if (userInitiated)
            {
                Message = _strings.Format("UpToDate", _updates.CurrentVersion);
                State = UpdateState.UpToDate;
            }
            else
            {
                State = UpdateState.Idle;
            }
        }
        catch (UpdateException ex)
        {
            _log?.Invoke($"check failed: {ex.Error}: {ex.Message} {ex.InnerException?.Message}");
            if (userInitiated)
            {
                Message = MessageFor(ex.Error);
                State = UpdateState.Failed;
            }
            else
            {
                State = UpdateState.Idle;
            }
        }
    }

    private async Task InstallAsync()
    {
        if (_available is not { } update)
        {
            return;
        }

        State = UpdateState.Downloading;
        Progress = 0;
        Message = _strings.Format("Downloading", update.Version);
        try
        {
            var progress = new Progress<double>(p => Progress = Math.Round(Math.Clamp(p, 0, 1) * 100));
            var staged = await Task.Run(() => _updates.DownloadAsync(update, progress, CancellationToken.None)).ConfigureAwait(true);

            State = UpdateState.Installing;
            Message = _strings.Format("Installing", update.Version);
            _updates.LaunchInstaller(staged);
            _lifetime.Shutdown();
        }
        catch (UpdateException ex)
        {
            _log?.Invoke($"install failed: {ex.Error}: {ex.Message} {ex.InnerException?.Message}");
            Message = MessageFor(ex.Error);
            State = UpdateState.Failed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _log?.Invoke($"install failed: {ex.GetType().Name}: {ex.Message}");
            Message = _strings["UpdateInstallFailed"];
            State = UpdateState.Failed;
        }
    }

    private string MessageFor(UpdateError error) => error switch
    {
        UpdateError.Network => _strings["UpdateNetwork"],
        UpdateError.SignatureInvalid or UpdateError.HashMismatch or UpdateError.UntrustedHost or UpdateError.PackageInvalid
            => _strings["UpdateTampered"],
        UpdateError.NotConfigured => _strings["UpdateNotConfigured"],
        UpdateError.InstallLocation => _strings["UpdateInstallLocation"],
        UpdateError.ElevationCancelled => _strings["UpdateElevationCancelled"],
        _ => _strings["UpdateInstallFailed"],
    };
}
