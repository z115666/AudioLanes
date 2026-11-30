namespace AudioLanes.Core.Models;

/// <summary>
/// An application as presented to the user: all sessions of the same executable
/// grouped together (browsers usually play audio from several processes).
/// </summary>
/// <param name="AppKey">Normalised executable name.</param>
/// <param name="DisplayName">Human friendly name.</param>
/// <param name="ProcessIds">Every process of the app with an audio session (playback or recording).</param>
/// <param name="Volume">Highest playback volume of the app, 0..1.</param>
/// <param name="IsMuted">True when every playback session is muted.</param>
/// <param name="IsActive">True while any session is active.</param>
/// <param name="PreferredDeviceId">Output the app is pinned to, or null for the system default.</param>
/// <param name="HasOutput">The app has playback sessions.</param>
/// <param name="HasInput">The app has recording (microphone) sessions.</param>
/// <param name="PreferredInputDeviceId">Microphone the app is pinned to, or null for the system default.</param>
public sealed record AudioApp(
    string AppKey,
    string DisplayName,
    IReadOnlyList<int> ProcessIds,
    float Volume,
    bool IsMuted,
    bool IsActive,
    string? PreferredDeviceId,
    bool HasOutput = true,
    bool HasInput = false,
    string? PreferredInputDeviceId = null);
