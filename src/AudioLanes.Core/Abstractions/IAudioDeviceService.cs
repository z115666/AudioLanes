using AudioLanes.Core.Models;

namespace AudioLanes.Core.Abstractions;

/// <summary>Enumerates audio output endpoints.</summary>
public interface IAudioDeviceService
{
    /// <summary>Returns the active render endpoints.</summary>
    IReadOnlyList<AudioDevice> GetOutputDevices();
}
