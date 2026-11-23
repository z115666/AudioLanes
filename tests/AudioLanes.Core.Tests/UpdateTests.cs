using System.IO.Compression;
using AudioLanes.Core.Updates;

namespace AudioLanes.Core.Tests;

public class SemVersionTests
{
    [Theory]
    [InlineData("0.1.0", true)]
    [InlineData("v1.20.3", true)]
    [InlineData("0.2.0+abc123", true)]
    [InlineData("0.1.4+967b2d1405b64362f9157b93c2cbcfc0131b0b85", true)]
    [InlineData("1.2", false)]
    [InlineData("1.2.3-beta", false)]
    [InlineData("01.2.3", false)]
    [InlineData("1.2.3.4", false)]
    [InlineData("", false)]
    public void Parses_strict_versions(string text, bool ok) => Assert.Equal(ok, SemVersion.TryParse(text, out _));

    [Fact]
    public void Informational_version_with_full_commit_sha_keeps_the_number() =>
        Assert.Equal("0.1.4", SemVersion.Parse("0.1.4+967b2d1405b64362f9157b93c2cbcfc0131b0b85").ToString());

    [Fact]
    public void Compares_numerically() => Assert.True(SemVersion.Parse("0.10.0") > SemVersion.Parse("0.9.9"));
}

public sealed class UpdateServiceTests : IDisposable
{
    private readonly UpdateTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public async Task Offers_a_newer_signed_version()
    {
        _kit.Publish(UpdateTestKit.ValidPackage());

        var info = await _kit.CreateService().CheckAsync(CancellationToken.None);

        Assert.Equal("0.2.0", info!.Version.ToString());
        Assert.Equal("Mejoras\nvarias", info.Notes);
    }

    [Fact]
    public async Task Same_or_older_version_is_not_offered()
    {
        _kit.Publish(UpdateTestKit.ValidPackage(), version: "0.1.0");
        Assert.Null(await _kit.CreateService().CheckAsync(CancellationToken.None));

        _kit.Publish(UpdateTestKit.ValidPackage(), version: "0.0.9");
        Assert.Null(await _kit.CreateService().CheckAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Tampered_manifest_is_rejected()
    {
        _kit.Publish(UpdateTestKit.ValidPackage(), tamperAfterSigning: true);
        var ex = await Assert.ThrowsAsync<UpdateException>(() => _kit.CreateService().CheckAsync(CancellationToken.None));
        Assert.Equal(UpdateError.SignatureInvalid, ex.Error);
    }

    [Fact]
    public async Task Manifest_signed_by_another_key_is_rejected()
    {
        _kit.Publish(UpdateTestKit.ValidPackage());
        using var other = new UpdateTestKit();
        var ex = await Assert.ThrowsAsync<UpdateException>(() => _kit.CreateService(publicKey: other.PublicKeyPem).CheckAsync(CancellationToken.None));
        Assert.Equal(UpdateError.SignatureInvalid, ex.Error);
    }

    [Fact]
    public async Task Missing_key_fails_closed_without_network()
    {
        var service = _kit.CreateService(publicKey: ManifestVerifier.NotConfiguredMarker);
        Assert.False(service.IsConfigured);
        var ex = await Assert.ThrowsAsync<UpdateException>(() => service.CheckAsync(CancellationToken.None));
        Assert.Equal(UpdateError.NotConfigured, ex.Error);
        Assert.Empty(_kit.Server.Requests);
    }

    [Fact]
    public async Task Package_on_untrusted_host_is_rejected_even_if_signed()
    {
        _kit.Publish(UpdateTestKit.ValidPackage(), url: "https://evil.example/AudioLanes.zip");
        var ex = await Assert.ThrowsAsync<UpdateException>(() => _kit.CreateService().CheckAsync(CancellationToken.None));
        Assert.Equal(UpdateError.UntrustedHost, ex.Error);
    }

    [Fact]
    public async Task Redirect_to_untrusted_host_is_rejected()
    {
        var package = UpdateTestKit.ValidPackage();
        _kit.Publish(package);
        _kit.Server.RedirectTo[UpdateTestKit.PackageUrl] = "https://evil.example/x.zip";
        var service = _kit.CreateService();
        var info = await service.CheckAsync(CancellationToken.None);

        var ex = await Assert.ThrowsAsync<UpdateException>(() => service.DownloadAsync(info!, null, CancellationToken.None));
        Assert.Equal(UpdateError.UntrustedHost, ex.Error);
    }

    [Fact]
    public async Task Downloads_verifies_and_stages_the_package()
    {
        _kit.Publish(UpdateTestKit.ValidPackage());
        var service = _kit.CreateService();
        var info = await service.CheckAsync(CancellationToken.None);
        var reports = new List<double>();

        var staged = await service.DownloadAsync(info!, new SyncProgress(reports), CancellationToken.None);

        Assert.Equal("v0.2.0", File.ReadAllText(Path.Combine(staged.Directory, "AudioLanes.exe")));
        Assert.True(File.Exists(Path.Combine(staged.Directory, "Assets", "AudioLanes.ico")));
        Assert.Equal(1.0, reports[^1]);
        Assert.Empty(Directory.GetFiles(_kit.WorkDir, "*.zip")); // package removed after extraction
    }

    [Fact]
    public async Task Hash_mismatch_discards_the_package()
    {
        _kit.Publish(UpdateTestKit.ValidPackage(), sha: new string('a', 64));
        var service = _kit.CreateService();
        var info = await service.CheckAsync(CancellationToken.None);

        var ex = await Assert.ThrowsAsync<UpdateException>(() => service.DownloadAsync(info!, null, CancellationToken.None));

        Assert.Equal(UpdateError.HashMismatch, ex.Error);
        Assert.Empty(Directory.GetDirectories(_kit.WorkDir));
    }

    [Fact]
    public async Task Package_larger_than_declared_is_rejected()
    {
        var package = UpdateTestKit.ValidPackage();
        _kit.Publish(package, size: package.Length - 10);
        var service = _kit.CreateService();
        var info = await service.CheckAsync(CancellationToken.None);

        var ex = await Assert.ThrowsAsync<UpdateException>(() => service.DownloadAsync(info!, null, CancellationToken.None));
        Assert.True(ex.Error is UpdateError.TooLarge or UpdateError.HashMismatch);
    }

    [Fact]
    public async Task Package_without_installer_is_rejected()
    {
        _kit.Publish(UpdateTestKit.BuildPackage(("AudioLanes.exe", "v0.2.0")));
        var service = _kit.CreateService();
        var info = await service.CheckAsync(CancellationToken.None);

        var ex = await Assert.ThrowsAsync<UpdateException>(() => service.DownloadAsync(info!, null, CancellationToken.None));
        Assert.Equal(UpdateError.PackageInvalid, ex.Error);
    }

    [Fact]
    public void Install_location_inside_the_work_folder_is_refused_before_closing_the_app()
    {
        var nested = Path.Combine(_kit.WorkDir, "app");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "AudioLanes.exe"), "x");
        var service = new UpdateService(new HttpClient(_kit.Server), new UpdateOptions
        {
            ManifestUrl = new Uri(UpdateTestKit.ManifestUrl),
            CurrentVersion = SemVersion.Parse("0.1.0"),
            PublicKeyPem = _kit.PublicKeyPem,
            WorkDirectory = _kit.WorkDir,
        }, nested);

        var ex = Assert.Throws<UpdateException>(() => service.EnsureInstallable());
        Assert.Equal(UpdateError.InstallLocation, ex.Error);
    }

    [Fact]
    public void Writable_install_location_needs_no_elevation() => Assert.False(_kit.CreateService().EnsureInstallable());

    private sealed class SyncProgress(List<double> sink) : IProgress<double>
    {
        public void Report(double value) => sink.Add(value);
    }
}

public sealed class SafeZipExtractorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "audiolanes-zip-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("../evil.exe")]
    [InlineData("sub/../../evil.exe")]
    [InlineData("/abs.exe")]
    [InlineData("C:/Windows/evil.exe")]
    [InlineData("..\\evil.exe")]
    public void Zip_slip_entries_are_rejected(string entryName)
    {
        Directory.CreateDirectory(_dir);
        var zip = Path.Combine(_dir, "p.zip");
        File.WriteAllBytes(zip, UpdateTestKit.BuildPackage((entryName, "x")));

        var ex = Assert.Throws<UpdateException>(() => SafeZipExtractor.Extract(zip, Path.Combine(_dir, "out"), 1_000_000, 100));
        Assert.Equal(UpdateError.PackageInvalid, ex.Error);
        Assert.False(File.Exists(Path.Combine(_dir, "evil.exe")));
    }

    [Fact]
    public void Zip_bomb_is_stopped_by_the_size_limit()
    {
        Directory.CreateDirectory(_dir);
        var zip = Path.Combine(_dir, "bomb.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        using (var w = new StreamWriter(archive.CreateEntry("big.bin", CompressionLevel.SmallestSize).Open()))
        {
            w.Write(new string('0', 2_000_000));
        }

        var ex = Assert.Throws<UpdateException>(() => SafeZipExtractor.Extract(zip, Path.Combine(_dir, "out"), 1_000_000, 100));
        Assert.Equal(UpdateError.TooLarge, ex.Error);
    }
}

public class CommandLineTests
{
    [Theory]
    [InlineData("simple", "simple")]
    [InlineData(@"C:\Program Files\AudioLanes", "\"C:\\Program Files\\AudioLanes\"")]
    [InlineData(@"C:\path with space\", "\"C:\\path with space\\\\\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("", "\"\"")]
    public void Quotes_like_CommandLineToArgvW_expects(string input, string expected) =>
        Assert.Equal(expected, AudioLanes.Core.Updates.CommandLine.Quote(input));

    [Fact]
    public void Joins_arguments_with_spaces() =>
        Assert.Equal("--target \"C:\\Program Files\\AudioLanes\" --pid 42",
            AudioLanes.Core.Updates.CommandLine.Join(["--target", @"C:\Program Files\AudioLanes", "--pid", "42"]));
}
