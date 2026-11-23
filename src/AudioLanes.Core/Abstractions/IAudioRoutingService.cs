namespace AudioLanes.Core.Abstractions;

/// <summary>
/// Per-process output device selection (the same mechanism used by
/// Windows "App volume and device preferences").
/// </summary>
public interface IAudioRoutingService
{
    /// <summary>False when the OS does not expose the routing API (feature detection).</summary>
    bool IsSupported { get; }

    /// <summary>Gets the device id the process is pinned to, or null when it follows the system default.</summary>
    string? GetPreferredDevice(int processId);

    /// <summary>Pins the process to a device. <paramref name="deviceId"/> null restores the system default.</summary>
    void SetPreferredDevice(int processId, string? deviceId);
}
