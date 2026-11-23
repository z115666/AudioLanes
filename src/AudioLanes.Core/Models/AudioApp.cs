namespace AudioLanes.Core.Models;

/// <summary>
/// An application as presented to the user: all sessions of the same executable
/// grouped together (browsers usually play audio from several processes).
/// </summary>
public sealed record AudioApp(
    string AppKey,
    string DisplayName,
    IReadOnlyList<int> ProcessIds,
    float Volume,
    bool IsMuted,
    bool IsActive,
    string? PreferredDeviceId);
