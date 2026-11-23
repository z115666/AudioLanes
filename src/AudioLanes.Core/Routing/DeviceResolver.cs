using AudioLanes.Core.Models;

namespace AudioLanes.Core.Routing;

/// <summary>Finds the current device that satisfies a remembered rule.</summary>
public static class DeviceResolver
{
    /// <summary>
    /// Exact id match first; otherwise a unique, case-insensitive name match (the endpoint id
    /// changes when a Bluetooth/USB device is re-paired). Returns null when nothing safe matches:
    /// an ambiguous name never routes audio to a guessed device.
    /// </summary>
    public static AudioDevice? Resolve(RoutingRule rule, IReadOnlyList<AudioDevice> devices)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(devices);

        var byId = devices.FirstOrDefault(d => string.Equals(d.Id, rule.DeviceId, StringComparison.OrdinalIgnoreCase));
        if (byId is not null)
        {
            return byId;
        }

        var byName = devices.Where(d => string.Equals(d.Name, rule.DeviceName, StringComparison.OrdinalIgnoreCase)).ToArray();
        return byName.Length == 1 ? byName[0] : null;
    }
}
