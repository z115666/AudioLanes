using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Validation;
using AudioLanes.Windows.Interop;

namespace AudioLanes.Windows;

/// <summary>Per-process output selection backed by <see cref="AudioPolicyConfig"/>.</summary>
public sealed class WindowsAudioRoutingService : IAudioRoutingService, IDisposable
{
    private readonly Lazy<AudioPolicyConfig?> _config = new(AudioPolicyConfig.TryCreate, LazyThreadSafetyMode.ExecutionAndPublication);

    public bool IsSupported => _config.Value is not null;

    /// <summary>Activation HRESULTs, written to the diagnostics log at start-up.</summary>
    public string Diagnostics
    {
        get
        {
            _ = _config.Value;
            return AudioPolicyConfig.LastDiagnostics;
        }
    }

    public string? GetPreferredDevice(int processId)
    {
        if (processId <= 0 || _config.Value is not { } config)
        {
            return null;
        }

        var id = config.GetPreferred((uint)processId);
        // Never trust an OS string blindly: anything unexpected is treated as "default".
        return InputValidator.IsValidDeviceId(id) ? id : null;
    }

    public void SetPreferredDevice(int processId, string? deviceId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId);
        if (deviceId is not null && !InputValidator.IsValidDeviceId(deviceId))
        {
            throw new ArgumentException("Invalid device id.", nameof(deviceId));
        }

        var config = _config.Value ?? throw new NotSupportedException("Per-app routing is not available on this system.");
        config.SetPreferred((uint)processId, deviceId);
    }

    public void Dispose()
    {
        if (_config.IsValueCreated)
        {
            _config.Value?.Dispose();
        }
    }
}
