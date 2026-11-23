using AudioLanes.Core.Models;

namespace AudioLanes.Core.Abstractions;

/// <summary>Reads and controls per-application audio sessions.</summary>
public interface IAudioSessionService
{
    /// <summary>Returns every live session on every active output endpoint.</summary>
    IReadOnlyList<AudioSessionInfo> GetSessions();

    /// <summary>Sets the volume (0..1) of every session owned by the given processes.</summary>
    void SetVolume(IReadOnlyCollection<int> processIds, float volume);

    /// <summary>Mutes or unmutes every session owned by the given processes.</summary>
    void SetMute(IReadOnlyCollection<int> processIds, bool muted);
}
