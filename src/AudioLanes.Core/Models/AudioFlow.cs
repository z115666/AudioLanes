namespace AudioLanes.Core.Models;

/// <summary>Direction of an audio endpoint or session.</summary>
public enum AudioFlow
{
    /// <summary>Playback: speakers, headphones, HDMI…</summary>
    Output = 0,

    /// <summary>Recording: microphones.</summary>
    Input = 1,
}
