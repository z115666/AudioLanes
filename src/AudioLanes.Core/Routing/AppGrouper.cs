using AudioLanes.Core.Models;

namespace AudioLanes.Core.Routing;

/// <summary>Groups raw sessions into one <see cref="AudioApp"/> per executable.</summary>
public static class AppGrouper
{
    /// <summary>
    /// Groups sessions by <see cref="AudioSessionInfo.AppKey"/>. Volume is the maximum of the group,
    /// the app is muted only when every session is muted, and the preferred device is resolved
    /// through <paramref name="preferredDeviceOf"/> (first non-null value across its processes).
    /// </summary>
    public static IReadOnlyList<AudioApp> Group(
        IEnumerable<AudioSessionInfo> sessions,
        Func<int, string?> preferredDeviceOf)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(preferredDeviceOf);

        return sessions
            .GroupBy(s => s.AppKey, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var pids = g.Select(s => s.ProcessId).Distinct().Order().ToArray();
                var preferred = pids.Select(preferredDeviceOf).FirstOrDefault(id => id is not null);
                var display = g.Select(s => s.DisplayName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? g.Key;
                return new AudioApp(
                    AppKey: g.Key,
                    DisplayName: display,
                    ProcessIds: pids,
                    Volume: g.Max(s => s.Volume),
                    IsMuted: g.All(s => s.IsMuted),
                    IsActive: g.Any(s => s.IsActive),
                    PreferredDeviceId: preferred);
            })
            .OrderByDescending(a => a.IsActive)
            .ThenBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }
}
