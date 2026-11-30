using AudioLanes.Core.Models;

namespace AudioLanes.Core.Routing;

/// <summary>Groups raw sessions into one <see cref="AudioApp"/> per executable.</summary>
public static class AppGrouper
{
    /// <summary>
    /// Groups playback and recording sessions by <see cref="AudioSessionInfo.AppKey"/>. Volume/mute come
    /// from playback sessions (max volume; muted only when every one is muted). Preferred devices are
    /// resolved through <paramref name="preferredDeviceOf"/> (first non-null value across the app's processes).
    /// </summary>
    public static IReadOnlyList<AudioApp> Group(
        IEnumerable<AudioSessionInfo> sessions,
        Func<int, AudioFlow, string?> preferredDeviceOf)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(preferredDeviceOf);

        return sessions
            .GroupBy(s => s.AppKey, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var output = g.Where(s => s.Flow == AudioFlow.Output).ToArray();
                var input = g.Where(s => s.Flow == AudioFlow.Input).ToArray();
                var pids = g.Select(s => s.ProcessId).Distinct().Order().ToArray();
                var outPids = output.Select(s => s.ProcessId).Distinct().Order().ToArray();
                var inPids = input.Select(s => s.ProcessId).Distinct().Order().ToArray();
                var display = g.Select(s => s.DisplayName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? g.Key;
                return new AudioApp(
                    AppKey: g.Key,
                    DisplayName: display,
                    ProcessIds: pids,
                    Volume: output.Length == 0 ? 1f : output.Max(s => s.Volume),
                    IsMuted: output.Length > 0 && output.All(s => s.IsMuted),
                    IsActive: g.Any(s => s.IsActive),
                    PreferredDeviceId: outPids.Select(p => preferredDeviceOf(p, AudioFlow.Output)).FirstOrDefault(id => id is not null),
                    HasOutput: output.Length > 0,
                    HasInput: input.Length > 0,
                    PreferredInputDeviceId: inPids.Select(p => preferredDeviceOf(p, AudioFlow.Input)).FirstOrDefault(id => id is not null));
            })
            .OrderByDescending(a => a.IsActive)
            .ThenBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }
}
