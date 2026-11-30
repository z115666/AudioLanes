namespace AudioLanes.Core.Models;

/// <summary>An active audio endpoint (speakers, headphones, microphone…).</summary>
/// <param name="Id">Stable Windows endpoint id, e.g. <c>{0.0.0.00000000}.{guid}</c>.</param>
/// <param name="Name">Friendly name shown to the user.</param>
/// <param name="IsDefault">True when this is the system default endpoint for its flow.</param>
/// <param name="Flow">Output (playback) or input (recording).</param>
public sealed record AudioDevice(string Id, string Name, bool IsDefault, AudioFlow Flow = AudioFlow.Output);
