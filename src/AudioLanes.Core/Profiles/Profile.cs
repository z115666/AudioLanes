using AudioLanes.Core.Models;

namespace AudioLanes.Core.Profiles;

/// <summary>A named set of routing rules, e.g. "Gaming" or "Trabajo".</summary>
public sealed record Profile(string Name, IReadOnlyList<RoutingRule> Rules);
