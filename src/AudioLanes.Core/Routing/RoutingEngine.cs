using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Validation;

namespace AudioLanes.Core.Routing;

/// <summary>Outcome of one refresh cycle.</summary>
/// <param name="Apps">Apps currently producing sessions.</param>
/// <param name="Devices">Active output devices.</param>
/// <param name="AutoRouted">Apps whose remembered rule was applied in this cycle (e.g. restarted app or reconnected device).</param>
/// <param name="UnresolvedRules">Apps with a rule whose device is not connected right now.</param>
/// <param name="InputDevices">Active input devices (microphones).</param>
public sealed record RefreshResult(
    IReadOnlyList<AudioApp> Apps,
    IReadOnlyList<AudioDevice> Devices,
    IReadOnlyList<string> AutoRouted,
    IReadOnlyList<string> UnresolvedRules,
    IReadOnlyList<AudioDevice>? InputDevices = null)
{
    public IReadOnlyList<AudioDevice> Inputs => InputDevices ?? [];
}

/// <summary>
/// Orchestrates devices, sessions and routing. Each <see cref="Refresh"/> takes a snapshot
/// and applies remembered rules to processes it has not routed yet, so an app that is
/// restarted, a browser that spawns a new audio process, or a device that is plugged back in
/// goes back to the remembered device automatically.
/// </summary>
public sealed class RoutingEngine
{
    private readonly IAudioDeviceService _devices;
    private readonly IAudioSessionService _sessions;
    private readonly IAudioRoutingService _routing;
    private readonly RuleBook _rules;

    // (pid, flow) -> device id we applied; lets us re-apply only when needed.
    private readonly Dictionary<(int Pid, AudioFlow Flow), string> _applied = [];
    private readonly object _gate = new();

    public RoutingEngine(
        IAudioDeviceService devices,
        IAudioSessionService sessions,
        IAudioRoutingService routing,
        RuleBook rules)
    {
        _devices = devices ?? throw new ArgumentNullException(nameof(devices));
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
    }

    public bool IsRoutingSupported => _routing.IsSupported;

    public RuleBook Rules => _rules;

    public RefreshResult Refresh()
    {
        lock (_gate)
        {
            var outputs = _devices.GetOutputDevices();
            var inputs = _devices.GetInputDevices();
            var sessions = _sessions.GetSessions();
            var autoRouted = new List<string>();
            var unresolved = new List<string>();

            var live = sessions.Select(s => (s.ProcessId, s.Flow)).ToHashSet();
            foreach (var stale in _applied.Keys.Where(k => !live.Contains((k.Pid, k.Flow))).ToArray())
            {
                _applied.Remove(stale);
            }

            if (_routing.IsSupported)
            {
                foreach (var group in sessions.GroupBy(s => (App: s.AppKey.ToLowerInvariant(), s.Flow)))
                {
                    var rule = _rules.Find(group.Key.App, group.Key.Flow);
                    if (rule is null)
                    {
                        continue;
                    }

                    var pids = group.Select(s => s.ProcessId).Distinct().ToArray();
                    var target = DeviceResolver.Resolve(rule, group.Key.Flow == AudioFlow.Input ? inputs : outputs);
                    if (target is null)
                    {
                        // Device unplugged: forget what we applied so the rule is re-applied when it comes back.
                        foreach (var pid in pids)
                        {
                            _applied.Remove((pid, group.Key.Flow));
                        }

                        if (!unresolved.Contains(group.Key.App, StringComparer.OrdinalIgnoreCase))
                        {
                            unresolved.Add(group.Key.App);
                        }

                        continue;
                    }

                    var routedNow = false;
                    foreach (var pid in pids)
                    {
                        if (_applied.TryGetValue((pid, group.Key.Flow), out var done) && done == target.Id)
                        {
                            continue;
                        }

                        if (!string.Equals(_routing.GetPreferredDevice(pid, group.Key.Flow), target.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            _routing.SetPreferredDevice(pid, target.Id, group.Key.Flow);
                            routedNow = true;
                        }

                        _applied[(pid, group.Key.Flow)] = target.Id;
                    }

                    if (routedNow && !autoRouted.Contains(group.Key.App, StringComparer.OrdinalIgnoreCase))
                    {
                        autoRouted.Add(group.Key.App);
                    }
                }
            }

            var apps = AppGrouper.Group(
                sessions,
                (pid, flow) => _routing.IsSupported ? _routing.GetPreferredDevice(pid, flow) : null);

            return new RefreshResult(apps, outputs, autoRouted, unresolved, inputs);
        }
    }

    /// <summary>
    /// Routes every process of an app to <paramref name="device"/> for <paramref name="flow"/>
    /// (null = system default) and optionally remembers the choice.
    /// </summary>
    public void Route(AudioApp app, AudioDevice? device, bool remember, AudioFlow flow = AudioFlow.Output)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!_routing.IsSupported)
        {
            throw new NotSupportedException("Per-app routing is not available on this system.");
        }

        if (device is not null && device.Flow != flow)
        {
            throw new ArgumentException("Device direction does not match the requested flow.", nameof(device));
        }

        lock (_gate)
        {
            foreach (var pid in app.ProcessIds)
            {
                _routing.SetPreferredDevice(pid, device?.Id, flow);
                if (device is null)
                {
                    _applied.Remove((pid, flow));
                }
                else
                {
                    _applied[(pid, flow)] = device.Id;
                }
            }

            if (device is not null && remember)
            {
                _rules.Remember(app.AppKey, device);
            }
            else
            {
                _rules.Forget(app.AppKey, flow);
            }
        }
    }

    /// <summary>
    /// Replaces the remembered rules with <paramref name="rules"/> (a profile). Running apps that had
    /// a rule which is not part of the new set go back to the system default; the next
    /// <see cref="Refresh"/> applies the new rules.
    /// </summary>
    public void ApplyRules(IReadOnlyList<RoutingRule> rules, IReadOnlyList<AudioApp> runningApps)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(runningApps);
        lock (_gate)
        {
            if (_routing.IsSupported)
            {
                foreach (var old in _rules.Rules)
                {
                    var keep = rules.Any(r => r.Flow == old.Flow && string.Equals(r.AppKey, old.AppKey, StringComparison.OrdinalIgnoreCase));
                    var app = runningApps.FirstOrDefault(a => string.Equals(a.AppKey, old.AppKey, StringComparison.OrdinalIgnoreCase));
                    if (keep || app is null)
                    {
                        continue;
                    }

                    foreach (var pid in app.ProcessIds)
                    {
                        _routing.SetPreferredDevice(pid, null, old.Flow);
                    }
                }
            }

            _rules.ReplaceAll(rules);
            _applied.Clear();
        }
    }

    /// <summary>Peak level (0..1) per app key, from the playback sessions of its processes.</summary>
    public IReadOnlyDictionary<string, float> GetPeaks(IReadOnlyList<AudioApp> apps)
    {
        ArgumentNullException.ThrowIfNull(apps);
        var peaks = _sessions.GetPeaks();
        return apps.ToDictionary(
            a => a.AppKey,
            a => a.ProcessIds.Select(p => peaks.TryGetValue(p, out var v) ? v : 0f).DefaultIfEmpty(0f).Max(),
            StringComparer.OrdinalIgnoreCase);
    }

    public void SetVolume(AudioApp app, float volume)
    {
        ArgumentNullException.ThrowIfNull(app);
        _sessions.SetVolume(app.ProcessIds, InputValidator.ClampVolume(volume));
    }

    public void SetMute(AudioApp app, bool muted)
    {
        ArgumentNullException.ThrowIfNull(app);
        _sessions.SetMute(app.ProcessIds, muted);
    }
}
