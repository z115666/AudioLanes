using AudioLanes.Core.Models;

namespace AudioLanes.Core.Abstractions;

/// <summary>
/// Per-process device selection (the same mechanism used by
/// Windows "App volume and device preferences").
/// </summary>
public interface IAudioRoutingService
{
    /// <summary>False when the OS does not expose the routing API (feature detection).</summary>
    bool IsSupported { get; }

    /// <summary>Device the process is pinned to for <paramref name="flow"/>, or null when it follows the system default.</summary>
    string? GetPreferredDevice(int processId, AudioFlow flow = AudioFlow.Output);

    /// <summary>Pins the process to a device. <paramref name="deviceId"/> null restores the system default.</summary>
    void SetPreferredDevice(int processId, string? deviceId, AudioFlow flow = AudioFlow.Output);
}
