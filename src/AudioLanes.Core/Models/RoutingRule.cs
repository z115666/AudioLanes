namespace AudioLanes.Core.Models;

/// <summary>
/// A remembered routing decision: "always send <see cref="AppKey"/> to this device".
/// The device name is stored as a fallback because endpoint ids can change when a
/// USB/Bluetooth device is re-paired.
/// </summary>
public sealed record RoutingRule(string AppKey, string DeviceId, string DeviceName);
