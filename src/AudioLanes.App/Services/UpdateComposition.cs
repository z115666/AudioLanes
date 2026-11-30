using System.Net;
using System.Reflection;
using AudioLanes.Core.Updates;

namespace AudioLanes.App;

/// <summary>Builds the signed update channel.</summary>
internal static class UpdateComposition
{
    /// <summary>
    /// Public, binaries-only repository. The source code stays private; authenticity comes from the
    /// ECDSA signature, not from the hosting (see docs/adr/0005-signed-self-update.md).
    /// </summary>
    public static readonly Uri ManifestUrl = new("https://github.com/z115666/AudioLanes-releases/releases/latest/download/latest.json");

    public static SemVersion CurrentVersion
    {
        get
        {
            var informational = typeof(UpdateComposition).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            return SemVersion.TryParse(informational, out var version) ? version : new SemVersion(0, 0, 0);
        }
    }

    public static UpdateService Create()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(15),
        };

        var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"AudioLanes/{CurrentVersion}");

        var options = new UpdateOptions
        {
            ManifestUrl = ManifestUrl,
            CurrentVersion = CurrentVersion,
#if STORE_BUILD
            // Microsoft Store builds are updated by the Store: the self-updater stays disabled (fail closed).
            PublicKeyPem = ManifestVerifier.NotConfiguredMarker,
#else
            PublicKeyPem = ManifestVerifier.LoadEmbeddedPublicKey(),
#endif
            WorkDirectory = UpdateHealth.DefaultWorkDirectory,
        };

        return new UpdateService(http, options, AppContext.BaseDirectory);
    }
}
