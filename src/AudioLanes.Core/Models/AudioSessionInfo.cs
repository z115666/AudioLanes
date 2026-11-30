namespace AudioLanes.Core.Models;

/// <summary>
/// Snapshot of one audio session reported by the operating system.
/// Several sessions (and processes) may belong to the same application.
/// </summary>
/// <param name="ProcessId">Owning process id.</param>
/// <param name="AppKey">Normalised executable name (lower case, e.g. <c>chrome.exe</c>).</param>
/// <param name="DisplayName">Human friendly name.</param>
/// <param name="EndpointId">Endpoint the session is currently using.</param>
/// <param name="Volume">Session volume, 0..1.</param>
/// <param name="IsMuted">Session mute state.</param>
/// <param name="IsActive">True while the session is playing/recording.</param>
/// <param name="Flow">Playback or recording session.</param>
public sealed record AudioSessionInfo(
    int ProcessId,
    string AppKey,
    string DisplayName,
    string EndpointId,
    float Volume,
    bool IsMuted,
    bool IsActive,
    AudioFlow Flow = AudioFlow.Output);
