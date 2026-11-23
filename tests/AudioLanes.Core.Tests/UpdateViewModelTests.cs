using System.Globalization;
using AudioLanes.Core.Updates;
using AudioLanes.Presentation;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.ViewModels;

namespace AudioLanes.Core.Tests;

public class UpdateViewModelTests
{
    private static readonly Strings Es = new(new CultureInfo("es-ES"));

    [Fact]
    public async Task Startup_check_shows_banner_only_when_an_update_exists()
    {
        var service = new FakeUpdates { Next = null };
        var vm = new UpdateViewModel(service, new FakeLifetime(), Es);

        await vm.CheckOnStartupAsync();
        Assert.False(vm.IsBannerVisible);

        service.Next = Offer();
        await vm.CheckOnStartupAsync();
        Assert.True(vm.IsInstallVisible);
        Assert.Equal("Nueva versión 0.2.0 disponible", vm.Message);
    }

    [Fact]
    public async Task Silent_check_hides_network_errors_but_manual_check_reports_them()
    {
        var service = new FakeUpdates { Fail = UpdateError.Network };
        var vm = new UpdateViewModel(service, new FakeLifetime(), Es);

        await vm.CheckOnStartupAsync();
        Assert.False(vm.IsBannerVisible);

        await vm.CheckCommand.ExecuteAsync();
        Assert.Equal(UpdateState.Failed, vm.State);
    }

    [Fact]
    public async Task One_click_install_downloads_launches_installer_and_exits()
    {
        var service = new FakeUpdates { Next = Offer() };
        var lifetime = new FakeLifetime();
        var vm = new UpdateViewModel(service, lifetime, Es);
        await vm.CheckCommand.ExecuteAsync();

        await vm.InstallCommand.ExecuteAsync();

        Assert.True(service.Launched);
        Assert.True(lifetime.Exited);
        Assert.Equal(UpdateState.Installing, vm.State);
    }

    [Fact]
    public async Task Tampered_package_is_reported_and_app_keeps_running()
    {
        var service = new FakeUpdates { Next = Offer(), DownloadFail = UpdateError.HashMismatch };
        var lifetime = new FakeLifetime();
        var vm = new UpdateViewModel(service, lifetime, Es);
        await vm.CheckCommand.ExecuteAsync();

        await vm.InstallCommand.ExecuteAsync();

        Assert.False(service.Launched);
        Assert.False(lifetime.Exited);
        Assert.Equal(UpdateState.Failed, vm.State);
        Assert.Contains("verificación de seguridad", vm.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rollback_notice_is_shown_on_start()
    {
        var vm = new UpdateViewModel(new FakeUpdates(), new FakeLifetime(), Es, failedVersion: "0.2.0");
        Assert.True(vm.IsBannerVisible);
        Assert.Contains("0.2.0", vm.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unconfigured_build_disables_checks()
    {
        var vm = new UpdateViewModel(new FakeUpdates { Configured = false }, new FakeLifetime(), Es);
        Assert.False(vm.CheckCommand.CanExecute(null));
    }

    [Fact]
    public void Release_notes_are_shown_as_plain_text() =>
        Assert.Equal("Añadido\n• Instalador Setup.exe\n• Más cosas", UpdateViewModel.PlainText("### Añadido\r\n- Instalador `Setup.exe`\n- **Más** cosas\n"));

    private static UpdateInfo Offer() =>
        new(SemVersion.Parse("0.2.0"), new Uri(UpdateTestKit.PackageUrl), new string('a', 64), 10, "notas");

    private sealed class FakeLifetime : IAppLifetime
    {
        public bool Exited { get; private set; }

        public void Shutdown() => Exited = true;
    }

    private sealed class FakeUpdates : IUpdateService
    {
        public bool Configured { get; init; } = true;

        public UpdateInfo? Next { get; set; }

        public UpdateError? Fail { get; init; }

        public UpdateError? DownloadFail { get; init; }

        public bool Launched { get; private set; }

        public bool IsConfigured => Configured;

        public SemVersion CurrentVersion => SemVersion.Parse("0.1.0");

        public Task<UpdateInfo?> CheckAsync(CancellationToken cancellationToken) =>
            Fail is { } e ? throw new UpdateException(e, "fail") : Task.FromResult(Next);

        public Task<StagedUpdate> DownloadAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken cancellationToken)
        {
            if (DownloadFail is { } e)
            {
                throw new UpdateException(e, "fail");
            }

            progress?.Report(1);
            return Task.FromResult(new StagedUpdate(update.Version, "staged"));
        }

        public void LaunchInstaller(StagedUpdate staged) => Launched = true;
    }
}
