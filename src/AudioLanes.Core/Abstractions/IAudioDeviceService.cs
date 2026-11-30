using AudioLanes.Core.Models;

namespace AudioLanes.Core.Abstractions;

/// <summary>Enumerates audio endpoints.</summary>
public interface IAudioDeviceService
{
    /// <summary>Returns the active playback endpoints.</summary>
    IReadOnlyList<AudioDevice> GetOutputDevices();

    /// <summary>Returns the active recording endpoints (microphones).</summary>
    IReadOnlyList<AudioDevice> GetInputDevices();
}
