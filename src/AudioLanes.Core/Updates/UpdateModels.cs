namespace AudioLanes.Core.Updates;

/// <summary>A verified update offer.</summary>
public sealed record UpdateInfo(SemVersion Version, Uri PackageUrl, string Sha256, long Size, string Notes);

/// <summary>An update downloaded, verified and extracted, ready to install.</summary>
public sealed record StagedUpdate(SemVersion Version, string Directory);

public enum UpdateError
{
    NotConfigured,
    Network,
    SignatureInvalid,
    ManifestInvalid,
    UntrustedHost,
    TooLarge,
    HashMismatch,
    PackageInvalid,
    InstallerMissing,
    InstallLocation,
    ElevationCancelled,
}

/// <summary>Any update failure. The update is never applied when this is thrown.</summary>
public sealed class UpdateException : Exception
{
    public UpdateException(UpdateError error, string message, Exception? inner = null)
        : base(message, inner) => Error = error;

    public UpdateException()
        : this(UpdateError.Network, "Update failed.")
    {
    }

    public UpdateException(string message)
        : this(UpdateError.Network, message)
    {
    }

    public UpdateException(string message, Exception innerException)
        : this(UpdateError.Network, message, innerException)
    {
    }

    public UpdateError Error { get; }
}

/// <summary>Update channel configuration.</summary>
public sealed class UpdateOptions
{
    /// <summary>Signed manifest (latest.json). Its signature is read from <c>ManifestUrl + ".sig"</c>.</summary>
    public required Uri ManifestUrl { get; init; }

    public required SemVersion CurrentVersion { get; init; }

    /// <summary>SubjectPublicKeyInfo PEM of the ECDSA P-256 release signing key.</summary>
    public required string PublicKeyPem { get; init; }

    /// <summary>Folder where packages are downloaded and staged.</summary>
    public required string WorkDirectory { get; init; }

    /// <summary>Hosts allowed for every request, including redirects.</summary>
    public IReadOnlySet<string> AllowedHosts { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    };

    public long MaxPackageBytes { get; init; } = 400L * 1024 * 1024;

    public long MaxExtractedBytes { get; init; } = 1024L * 1024 * 1024;

    public int MaxEntries { get; init; } = 5000;

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(30);
}
