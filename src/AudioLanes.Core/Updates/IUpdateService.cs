namespace AudioLanes.Core.Updates;

public interface IUpdateService
{
    /// <summary>False when no release signing key is embedded: updates stay disabled.</summary>
    bool IsConfigured { get; }

    SemVersion CurrentVersion { get; }

    /// <summary>Returns a verified newer version, or null when up to date.</summary>
    Task<UpdateInfo?> CheckAsync(CancellationToken cancellationToken);

    /// <summary>Downloads, verifies the SHA-256 and extracts the package.</summary>
    Task<StagedUpdate> DownloadAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken cancellationToken);

    /// <summary>Starts the external installer; the caller must exit the app right after.</summary>
    void LaunchInstaller(StagedUpdate staged);
}
