using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;

namespace AudioLanes.Core.Routing;

/// <summary>Outcome of one refresh cycle.</summary>
/// <param name="Apps">Apps currently producing sessions.</param>
/// <param name="Devices">Active output devices.</param>
/// <param name="AutoRouted">Apps whose remembered rule was applied in this cycle.</param>
/// <param name="UnresolvedRules">Apps with a rule whose device is not connected right now.</param>
public sealed record RefreshResult(
    IReadOnlyList<AudioApp> Apps,
    IReadOnlyList<AudioDevice> Devices,
    IReadOnlyList<string> AutoRouted,
    IReadOnlyList<string> UnresolvedRules);

/// <summary>
/// Orchestrates devices, sessions and routing. Each <see cref="Refresh"/> takes a snapshot
/// and applies remembered rules to processes it has not routed yet, so an app that is
/// restarted (or a browser that spawns a new audio process) goes back to its device.
/// </summary>
public sealed class RoutingEngine
{
    private readonly IAudioDeviceService _devices;
    private readonly IAudioSessionService _sessions;
    private readonly IAudioRoutingService _routing;
    private readonly RuleBook _rules;

    // pid -> device id we applied; lets us re-apply only when needed.
    private readonly Dictionary<int, string> _applied = [];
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
            var devices = _devices.GetOutputDevices();
            var sessions = _sessions.GetSessions();
            var autoRouted = new List<string>();
            var unresolved = new List<string>();

            var livePids = sessions.Select(s => s.ProcessId).ToHashSet();
            foreach (var stale in _applied.Keys.Where(pid => !livePids.Contains(pid)).ToArray())
            {
                _applied.Remove(stale);
            }

            if (_routing.IsSupported)
            {
                foreach (var group in sessions.GroupBy(s => s.AppKey, StringComparer.OrdinalIgnoreCase))
                {
                    var rule = _rules.Find(group.Key);
                    if (rule is null)
                    {
                        continue;
                    }

                    var target = DeviceResolver.Resolve(rule, devices);
                    if (target is null)
                    {
                        unresolved.Add(group.Key);
                        continue;
                    }

                    var routedNow = false;
                    foreach (var pid in group.Select(s => s.ProcessId).Distinct())
                    {
                        if (_applied.TryGetValue(pid, out var done) && done == target.Id)
                        {
                            continue;
                        }

                        if (!string.Equals(_routing.GetPreferredDevice(pid), target.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            _routing.SetPreferredDevice(pid, target.Id);
                            routedNow = true;
                        }

                        _applied[pid] = target.Id;
                    }

                    if (routedNow)
                    {
                        autoRouted.Add(group.Key);
                    }
                }
            }

            var apps = AppGrouper.Group(
                sessions,
                pid => _routing.IsSupported ? _routing.GetPreferredDevice(pid) : null);

            return new RefreshResult(apps, devices, autoRouted, unresolved);
        }
    }

    /// <summary>
    /// Routes every process of an app to <paramref name="device"/> (null = system default)
    /// and optionally remembers the choice.
    /// </summary>
    public void Route(AudioApp app, AudioDevice? device, bool remember)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!_routing.IsSupported)
        {
            throw new NotSupportedException("Per-app routing is not available on this system.");
        }

        lock (_gate)
        {
            foreach (var pid in app.ProcessIds)
            {
                _routing.SetPreferredDevice(pid, device?.Id);
                if (device is null)
                {
                    _applied.Remove(pid);
                }
                else
                {
                    _applied[pid] = device.Id;
                }
            }

            if (device is null)
            {
                _rules.Forget(app.AppKey);
            }
            else if (remember)
            {
                _rules.Remember(app.AppKey, device);
            }
            else
            {
                _rules.Forget(app.AppKey);
            }
        }
    }

    public void SetVolume(AudioApp app, float volume)
    {
        ArgumentNullException.ThrowIfNull(app);
        _sessions.SetVolume(app.ProcessIds, Validation.InputValidator.ClampVolume(volume));
    }

    public void SetMute(AudioApp app, bool muted)
    {
        ArgumentNullException.ThrowIfNull(app);
        _sessions.SetMute(app.ProcessIds, muted);
    }
}
