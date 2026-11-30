using AudioLanes.Core.Models;

namespace AudioLanes.Core.Abstractions;

/// <summary>Reads and controls per-application audio sessions.</summary>
public interface IAudioSessionService
{
    /// <summary>Returns every live playback and recording session on every active endpoint.</summary>
    IReadOnlyList<AudioSessionInfo> GetSessions();

    /// <summary>Current peak level (0..1) of the playback sessions of each process.</summary>
    IReadOnlyDictionary<int, float> GetPeaks();

    /// <summary>Sets the volume (0..1) of every playback session owned by the given processes.</summary>
    void SetVolume(IReadOnlyCollection<int> processIds, float volume);

    /// <summary>Mutes or unmutes every playback session owned by the given processes.</summary>
    void SetMute(IReadOnlyCollection<int> processIds, bool muted);
}
