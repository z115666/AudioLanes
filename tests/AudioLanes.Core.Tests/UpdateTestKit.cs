using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using AudioLanes.Core.Updates;

namespace AudioLanes.Core.Tests;

/// <summary>Release-signing key, fake HTTP server and package builder for update tests.</summary>
internal sealed class UpdateTestKit : IDisposable
{
    public const string ManifestUrl = "https://github.com/z115666/AudioLanes-releases/releases/latest/download/latest.json";
    public const string PackageUrl = "https://github.com/z115666/AudioLanes-releases/releases/download/v0.2.0/AudioLanes-v0.2.0-win-x64.zip";

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public UpdateTestKit()
    {
        Root = Path.Combine(Path.GetTempPath(), "audiolanes-upd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        AppDir = Path.Combine(Root, "app");
        Directory.CreateDirectory(AppDir);
        File.WriteAllText(Path.Combine(AppDir, "AudioLanes.exe"), "v0.1.0");
        WorkDir = Path.Combine(Root, "work");
    }

    public string Root { get; }

    public string AppDir { get; }

    public string WorkDir { get; }

    public FakeHandler Server { get; } = new();

    public string PublicKeyPem => _key.ExportSubjectPublicKeyInfoPem();

    public string Sign(byte[] data) => Convert.ToBase64String(_key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));

    public static byte[] BuildPackage(params (string Name, string Content)[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var w = new StreamWriter(zip.CreateEntry(name).Open());
                w.Write(content);
            }
        }

        return ms.ToArray();
    }

    public static byte[] ValidPackage() =>
        BuildPackage(("AudioLanes.exe", "v0.2.0"), ("AudioLanes.Updater.exe", "installer"), ("Assets/AudioLanes.ico", "ico"));

    /// <summary>Publishes a signed manifest for <paramref name="package"/>.</summary>
    public void Publish(byte[] package, string version = "0.2.0", string url = PackageUrl, string? sha = null, long? size = null, bool tamperAfterSigning = false)
    {
        var hash = sha ?? Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant();
        var json = Encoding.UTF8.GetBytes($$"""{"schemaVersion":1,"version":"{{version}}","url":"{{url}}","sha256":"{{hash}}","size":{{size ?? package.Length}},"notes":"Mejoras\nvarias"}""");
        var signature = Sign(json);
        if (tamperAfterSigning)
        {
            json = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(json).Replace("Mejoras", "Mejorax", StringComparison.Ordinal));
        }

        Server.Routes[ManifestUrl] = json;
        Server.Routes[ManifestUrl + ".sig"] = Encoding.ASCII.GetBytes(signature);
        Server.Routes[url] = package;
    }

    public UpdateService CreateService(string? publicKey = null, string current = "0.1.0") =>
        new(new HttpClient(Server), new UpdateOptions
        {
            ManifestUrl = new Uri(ManifestUrl),
            CurrentVersion = SemVersion.Parse(current),
            PublicKeyPem = publicKey ?? PublicKeyPem,
            WorkDirectory = WorkDir,
        }, AppDir);

    public void Dispose()
    {
        _key.Dispose();
        Server.Dispose();
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}

internal sealed class FakeHandler : HttpMessageHandler
{
    public Dictionary<string, byte[]> Routes { get; } = new(StringComparer.Ordinal);

    /// <summary>Simulates a redirect: the response says it came from this URL.</summary>
    public Dictionary<string, string> RedirectTo { get; } = new(StringComparer.Ordinal);

    public List<string> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        Requests.Add(url);
        if (RedirectTo.TryGetValue(url, out var final))
        {
            request.RequestUri = new Uri(final);
        }

        var response = Routes.TryGetValue(url, out var body)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
        response.RequestMessage = request;
        return Task.FromResult(response);
    }
}
