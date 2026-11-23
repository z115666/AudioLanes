using System.Globalization;
using AudioLanes.Core.Models;
using AudioLanes.Core.Routing;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.ViewModels;

namespace AudioLanes.Core.Tests;

public class MainViewModelTests
{
    private readonly FakeDevices _devices = new();
    private readonly FakeSessions _sessions = new();
    private readonly FakeRouting _routing = new();
    private readonly MemoryRuleStore _store = new();
    private readonly ManualTime _time = new();

    private MainViewModel Create(bool confirm = true) =>
        new(new RoutingEngine(_devices, _sessions, _routing, new RuleBook(_store)), new FakePrompts(confirm), new Strings(new CultureInfo("es-ES")), _time);

    [Fact]
    public async Task Refresh_builds_rows_and_outputs()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome").Add(20, "nightcorestudio.exe", "Nightcore Studio");
        var vm = Create();

        await vm.RefreshAsync();

        Assert.Equal(2, vm.Apps.Count);
        Assert.False(vm.IsEmpty);
        Assert.Equal(3, vm.Outputs.Count); // default + 2 devices
        Assert.Equal("Predeterminado (Altavoces)", vm.Outputs[0].Label);
        Assert.All(vm.Apps, a => Assert.True(a.SelectedOutput!.IsDefaultOption));
    }

    [Fact]
    public async Task Selecting_an_output_routes_the_app()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome");
        var vm = Create();
        await vm.RefreshAsync();
        var row = vm.Apps.Single();

        row.SelectedOutput = vm.Outputs.Single(o => o.DeviceId == Ids.Headphones);
        await WaitUntil(() => !row.IsBusy);

        Assert.Equal(Ids.Headphones, _routing.Preferred[10]);
        Assert.Equal("Google Chrome → Auriculares", vm.StatusMessage);
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task Remember_toggle_saves_a_rule()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome");
        var vm = Create();
        await vm.RefreshAsync();
        var row = vm.Apps.Single();
        row.SelectedOutput = vm.Outputs.Single(o => o.DeviceId == Ids.Headphones);
        await WaitUntil(() => !row.IsBusy);

        row.RememberChoice = true;
        await WaitUntil(() => !row.IsBusy);

        Assert.Equal(Ids.Headphones, Assert.Single(_store.Saved).DeviceId);
    }

    [Fact]
    public async Task Os_snapshot_does_not_echo_back_to_the_os()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome", volume: 0.3f);
        _routing.Preferred[10] = Ids.Headphones;
        var vm = Create();

        await vm.RefreshAsync();

        var row = vm.Apps.Single();
        Assert.Equal(30, row.Volume);
        Assert.Equal(Ids.Headphones, row.SelectedOutput!.DeviceId);
        Assert.Empty(_routing.SetCalls);
        Assert.Empty(_sessions.VolumeCalls);
    }

    [Fact]
    public async Task User_volume_edit_is_not_overwritten_during_grace_period()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome", volume: 0.3f);
        var vm = Create();
        await vm.RefreshAsync();
        var row = vm.Apps.Single();

        row.Volume = 80;
        await WaitUntil(() => !row.IsBusy);
        await vm.RefreshAsync(); // fake OS still reports 0.3
        Assert.Equal(80, row.Volume);

        _time.Advance(TimeSpan.FromSeconds(5));
        await vm.RefreshAsync();
        Assert.Equal(30, row.Volume);
    }

    [Fact]
    public async Task Rows_disappear_when_sessions_end_and_filter_applies()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome").Add(20, "nightcorestudio.exe", "Nightcore Studio");
        var vm = Create();
        await vm.RefreshAsync();

        vm.SearchText = "night";
        Assert.Equal("nightcorestudio.exe", Assert.Single(vm.Apps).AppKey);

        vm.SearchText = string.Empty;
        _sessions.Sessions.RemoveAll(s => s.ProcessId == 20);
        await vm.RefreshAsync();
        Assert.Equal("chrome.exe", Assert.Single(vm.Apps).AppKey);
    }

    [Fact]
    public async Task Disconnected_device_falls_back_to_default_option()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome");
        _routing.Preferred[10] = Ids.Headphones;
        var vm = Create();
        await vm.RefreshAsync();

        _devices.Devices.RemoveAll(d => d.Id == Ids.Headphones);
        await vm.RefreshAsync();

        Assert.Equal(2, vm.Outputs.Count);
        Assert.True(vm.Apps.Single().SelectedOutput!.IsDefaultOption);
    }

    [Fact]
    public async Task Reset_requires_confirmation()
    {
        _sessions.Add(10, "chrome.exe", "Google Chrome");
        _store.Saved.Add(new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares"));
        var declined = Create(confirm: false);
        await declined.RefreshAsync();
        var callsBefore = _routing.SetCalls.Count;

        await declined.ResetAllCommand.ExecuteAsync();
        Assert.Equal(callsBefore, _routing.SetCalls.Count);
        Assert.Single(_store.Saved);

        var accepted = Create(confirm: true);
        await accepted.RefreshAsync();
        await accepted.ResetAllCommand.ExecuteAsync();
        Assert.Empty(_store.Saved);
        Assert.Null(_routing.Preferred[10]);
    }

    [Fact]
    public void Unsupported_system_shows_warning_and_disables_reset()
    {
        _routing.IsSupported = false;
        var vm = Create();
        Assert.True(vm.ShowUnsupportedWarning);
        Assert.False(vm.ResetAllCommand.CanExecute(null));
    }

    [Fact]
    public void Every_message_has_both_translations() => Assert.Empty(Strings.MissingTranslations());

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }
}
