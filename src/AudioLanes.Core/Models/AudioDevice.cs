namespace AudioLanes.Core.Models;

/// <summary>An active audio output endpoint (speakers, headphones, HDMI...).</summary>
/// <param name="Id">Stable Windows endpoint id, e.g. <c>{0.0.0.00000000}.{guid}</c>.</param>
/// <param name="Name">Friendly name shown to the user.</param>
/// <param name="IsDefault">True when this is the system default multimedia output.</param>
public sealed record AudioDevice(string Id, string Name, bool IsDefault);
