namespace AudioLanes.Core.Abstractions;

/// <summary>Registers the app to start when the user signs in.</summary>
public interface IStartupService
{
    bool IsEnabled { get; }

    /// <summary>Returns the effective state (Windows or a policy may refuse the change).</summary>
    Task<bool> SetEnabledAsync(bool enabled);
}
