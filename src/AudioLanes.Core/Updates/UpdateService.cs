using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace AudioLanes.Core.Updates;

/// <summary>
/// Signed update channel. Order of checks: allowed host → size cap → ECDSA signature → manifest
/// validation → newer version (anti-downgrade) → package host → size cap → SHA-256 → safe extraction.
/// </summary>
public sealed class UpdateService : IUpdateService
{
    public const string UpdaterFileName = "AudioLanes.Updater.exe";
    public const string AppFileName = "AudioLanes.exe";

    private readonly HttpClient _http;
    private readonly UpdateOptions _options;
    private readonly string _appDirectory;

    public UpdateService(HttpClient http, UpdateOptions options, string appDirectory)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        ArgumentException.ThrowIfNullOrWhiteSpace(appDirectory);
        _appDirectory = Path.GetFullPath(appDirectory);
    }

    public bool IsConfigured => ManifestVerifier.IsConfigured(_options.PublicKeyPem);

    public SemVersion CurrentVersion => _options.CurrentVersion;

    public async Task<UpdateInfo?> CheckAsync(CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new UpdateException(UpdateError.NotConfigured, "Updates are not configured.");
        }

        var manifest = await GetSmallAsync(_options.ManifestUrl, UpdateManifest.MaxManifestBytes, cancellationToken).ConfigureAwait(false);
        var signatureBytes = await GetSmallAsync(new Uri(_options.ManifestUrl + ".sig"), 1024, cancellationToken).ConfigureAwait(false);

        if (!ManifestVerifier.Verify(manifest, Encoding.ASCII.GetString(signatureBytes), _options.PublicKeyPem))
        {
            throw new UpdateException(UpdateError.SignatureInvalid, "Manifest signature is not valid.");
        }

        var info = UpdateManifest.Parse(manifest, _options.AllowedHosts);
        if (info.Size > _options.MaxPackageBytes)
        {
            throw new UpdateException(UpdateError.TooLarge, "Package is larger than allowed.");
        }

        return info.Version > _options.CurrentVersion ? info : null;
    }

    public async Task<StagedUpdate> DownloadAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (update.Version <= _options.CurrentVersion)
        {
            throw new UpdateException(UpdateError.ManifestInvalid, "Refusing to install an older or equal version.");
        }

        Directory.CreateDirectory(_options.WorkDirectory);
        var package = Path.Combine(_options.WorkDirectory, $"package-{update.Version}.zip");
        var staging = Path.Combine(_options.WorkDirectory, $"staged-{update.Version}");
        DeleteQuietly(package);
        DeleteDirectoryQuietly(staging);

        try
        {
            using (var response = await SendAsync(update.PackageUrl, cancellationToken).ConfigureAwait(false))
            {
                if (response.Content.Headers.ContentLength is long declared && declared != update.Size)
                {
                    throw new UpdateException(UpdateError.HashMismatch, "Package size does not match the manifest.");
                }

                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                await using (var output = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    long total = 0;
                    int read;
                    while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        total += read;
                        if (total > update.Size || total > _options.MaxPackageBytes)
                        {
                            throw new UpdateException(UpdateError.TooLarge, "Package is larger than declared.");
                        }

                        hash.AppendData(buffer, 0, read);
                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        progress?.Report((double)total / update.Size);
                    }
                }

                var actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(actual), Encoding.ASCII.GetBytes(update.Sha256)))
                {
                    throw new UpdateException(UpdateError.HashMismatch, "Package SHA-256 does not match the signed manifest.");
                }
            }

            SafeZipExtractor.Extract(package, staging, _options.MaxExtractedBytes, _options.MaxEntries);
            if (!File.Exists(Path.Combine(staging, AppFileName)) || !File.Exists(Path.Combine(staging, UpdaterFileName)))
            {
                throw new UpdateException(UpdateError.PackageInvalid, "Package does not contain the application and its installer.");
            }

            return new StagedUpdate(update.Version, staging);
        }
        catch
        {
            DeleteDirectoryQuietly(staging);
            throw;
        }
        finally
        {
            DeleteQuietly(package);
        }
    }

    public void LaunchInstaller(StagedUpdate staged)
    {
        ArgumentNullException.ThrowIfNull(staged);
        var source = Path.Combine(staged.Directory, UpdaterFileName);
        if (!File.Exists(source))
        {
            throw new UpdateException(UpdateError.InstallerMissing, "Installer not found in the staged package.");
        }

        var needsElevation = EnsureInstallable();

        // The installer runs from the work directory so it can replace the application folder.
        // A per-run name avoids clashing with an installer that is still running or held by an antivirus scan.
        foreach (var old in Directory.EnumerateFiles(_options.WorkDirectory, "AudioLanes.Updater-*.exe"))
        {
            DeleteQuietly(old);
        }

        var installer = Path.Combine(_options.WorkDirectory, $"AudioLanes.Updater-{Guid.NewGuid():N}.exe");
        File.Copy(source, installer, overwrite: false);

        string[] arguments =
        [
            "--pid", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--source", Path.TrimEndingDirectorySeparator(staged.Directory),
            "--target", Path.TrimEndingDirectorySeparator(_appDirectory),
            "--version", staged.Version.ToString(),
            "--work", Path.TrimEndingDirectorySeparator(Path.GetFullPath(_options.WorkDirectory)),
        ];

        ProcessStartInfo start;
        if (needsElevation)
        {
            // Installed under Program Files: the installer asks for UAC consent ("runas").
            // ShellExecute cannot take an argument list, so arguments are quoted with CommandLine rules.
            start = new ProcessStartInfo(installer, CommandLine.Join(arguments))
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = _options.WorkDirectory,
            };
        }
        else
        {
            // Arguments are passed as a list (no shell, no string concatenation).
            start = new ProcessStartInfo(installer)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = _options.WorkDirectory,
            };
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }
        }

        try
        {
            using var process = Process.Start(start)
                ?? throw new UpdateException(UpdateError.InstallerMissing, "Installer could not be started.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new UpdateException(UpdateError.ElevationCancelled, "The administrator permission request was cancelled.", ex);
        }
    }

    /// <summary>
    /// Fails before the app closes if the installer could not do its job (the app folder must not overlap
    /// the work folder). Returns true when the folder that contains the app is not writable by the user
    /// (e.g. Program Files), so the installer must run elevated.
    /// </summary>
    internal bool EnsureInstallable()
    {
        var app = Path.TrimEndingDirectorySeparator(_appDirectory);
        var work = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_options.WorkDirectory));
        if (IsInside(work, app) || IsInside(app, work) || string.Equals(app, work, StringComparison.OrdinalIgnoreCase))
        {
            throw new UpdateException(UpdateError.InstallLocation, "The app folder overlaps the update work folder.");
        }

        var parent = Path.GetDirectoryName(app);
        if (parent is null || !File.Exists(Path.Combine(app, AppFileName)))
        {
            throw new UpdateException(UpdateError.InstallLocation, "The app is not running from an installable folder.");
        }

        var probe = Path.Combine(parent, $".audiolanes-write-test-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(probe);
            Directory.Delete(probe);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static bool IsInside(string path, string root) =>
        path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private async Task<byte[]> GetSmallAsync(Uri url, int maxBytes, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(url, cancellationToken).ConfigureAwait(false);
        if (response.Content.Headers.ContentLength > maxBytes)
        {
            throw new UpdateException(UpdateError.TooLarge, "Response is larger than allowed.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                throw new UpdateException(UpdateError.TooLarge, "Response is larger than allowed.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private async Task<HttpResponseMessage> SendAsync(Uri url, CancellationToken cancellationToken)
    {
        EnsureAllowed(url);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.RequestTimeout);

        HttpResponseMessage response;
        try
        {
            response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new UpdateException(UpdateError.Network, "Could not reach the update server.", ex);
        }

        try
        {
            // Redirects are followed by the handler: re-check where we actually ended up.
            EnsureAllowed(response.RequestMessage?.RequestUri ?? url);
            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateException(UpdateError.Network, $"Update server returned {(int)response.StatusCode}.");
            }

            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private void EnsureAllowed(Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttps || !_options.AllowedHosts.Contains(url.Host) || !string.IsNullOrEmpty(url.UserInfo))
        {
            throw new UpdateException(UpdateError.UntrustedHost, $"Host '{url.Host}' is not allowed.");
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void DeleteDirectoryQuietly(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
