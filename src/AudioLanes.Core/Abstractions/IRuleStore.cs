using AudioLanes.Core.Models;

namespace AudioLanes.Core.Abstractions;

/// <summary>Persists remembered routing rules.</summary>
public interface IRuleStore
{
    IReadOnlyList<RoutingRule> Load();

    void Save(IReadOnlyList<RoutingRule> rules);
}
