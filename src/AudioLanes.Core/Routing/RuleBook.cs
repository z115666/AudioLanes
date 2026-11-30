using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Validation;

namespace AudioLanes.Core.Routing;

/// <summary>In-memory set of remembered rules (one per app and flow) backed by an <see cref="IRuleStore"/>.</summary>
public sealed class RuleBook
{
    private readonly IRuleStore _store;
    private readonly Dictionary<(string App, AudioFlow Flow), RoutingRule> _rules = new(new KeyComparer());
    private readonly object _gate = new();

    public RuleBook(IRuleStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        foreach (var rule in _store.Load())
        {
            _rules[(rule.AppKey, rule.Flow)] = rule;
        }
    }

    public IReadOnlyList<RoutingRule> Rules
    {
        get
        {
            lock (_gate)
            {
                return _rules.Values
                    .OrderBy(r => r.AppKey, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.Flow)
                    .ToArray();
            }
        }
    }

    public RoutingRule? Find(string appKey, AudioFlow flow = AudioFlow.Output)
    {
        lock (_gate)
        {
            return _rules.TryGetValue((appKey, flow), out var rule) ? rule : null;
        }
    }

    /// <summary>Adds or replaces the rule for an app and the device's flow, and persists the set.</summary>
    public void Remember(string appKey, AudioDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (!InputValidator.IsValidAppKey(appKey))
        {
            throw new ArgumentException("Invalid application key.", nameof(appKey));
        }

        if (!InputValidator.IsValidDeviceId(device.Id) || !InputValidator.IsValidName(device.Name))
        {
            throw new ArgumentException("Invalid device.", nameof(device));
        }

        lock (_gate)
        {
            _rules[(appKey, device.Flow)] = new RoutingRule(appKey.ToLowerInvariant(), device.Id, device.Name, device.Flow);
            _store.Save(_rules.Values.ToArray());
        }
    }

    /// <summary>Removes the rule for an app and flow (no-op when absent) and persists the set.</summary>
    public bool Forget(string appKey, AudioFlow flow = AudioFlow.Output)
    {
        lock (_gate)
        {
            if (!_rules.Remove((appKey, flow)))
            {
                return false;
            }

            _store.Save(_rules.Values.ToArray());
            return true;
        }
    }

    /// <summary>Replaces every rule at once (used when a profile is applied) and persists the set.</summary>
    public void ReplaceAll(IEnumerable<RoutingRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        lock (_gate)
        {
            _rules.Clear();
            foreach (var rule in rules)
            {
                if (InputValidator.IsValidAppKey(rule.AppKey) && InputValidator.IsValidDeviceId(rule.DeviceId) && InputValidator.IsValidName(rule.DeviceName))
                {
                    _rules[(rule.AppKey, rule.Flow)] = rule with { AppKey = rule.AppKey.ToLowerInvariant() };
                }
            }

            _store.Save(_rules.Values.ToArray());
        }
    }

    private sealed class KeyComparer : IEqualityComparer<(string App, AudioFlow Flow)>
    {
        public bool Equals((string App, AudioFlow Flow) x, (string App, AudioFlow Flow) y) =>
            x.Flow == y.Flow && string.Equals(x.App, y.App, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string App, AudioFlow Flow) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.App), obj.Flow);
    }
}
