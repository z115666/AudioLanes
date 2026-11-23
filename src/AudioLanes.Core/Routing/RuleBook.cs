using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Validation;

namespace AudioLanes.Core.Routing;

/// <summary>In-memory set of remembered rules (one per app) backed by an <see cref="IRuleStore"/>.</summary>
public sealed class RuleBook
{
    private readonly IRuleStore _store;
    private readonly Dictionary<string, RoutingRule> _rules = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public RuleBook(IRuleStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        foreach (var rule in _store.Load())
        {
            _rules[rule.AppKey] = rule;
        }
    }

    public IReadOnlyList<RoutingRule> Rules
    {
        get
        {
            lock (_gate)
            {
                return _rules.Values.OrderBy(r => r.AppKey, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }
    }

    public RoutingRule? Find(string appKey)
    {
        lock (_gate)
        {
            return _rules.TryGetValue(appKey, out var rule) ? rule : null;
        }
    }

    /// <summary>Adds or replaces the rule for an app and persists the set.</summary>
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
            _rules[appKey] = new RoutingRule(appKey.ToLowerInvariant(), device.Id, device.Name);
            _store.Save(_rules.Values.ToArray());
        }
    }

    /// <summary>Removes the rule for an app (no-op when absent) and persists the set.</summary>
    public bool Forget(string appKey)
    {
        lock (_gate)
        {
            if (!_rules.Remove(appKey))
            {
                return false;
            }

            _store.Save(_rules.Values.ToArray());
            return true;
        }
    }
}
