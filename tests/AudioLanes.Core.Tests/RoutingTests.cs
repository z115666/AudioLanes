using AudioLanes.Core.Models;
using AudioLanes.Core.Routing;

namespace AudioLanes.Core.Tests;

public class DeviceResolverTests
{
    private static readonly AudioDevice[] Devices =
    [
        new(Ids.Speakers, "Altavoces", true),
        new(Ids.Headphones, "Auriculares", false),
    ];

    [Fact]
    public void Resolves_by_id_first() =>
        Assert.Equal(Ids.Headphones, DeviceResolver.Resolve(new RoutingRule("a.exe", Ids.Headphones, "Otro nombre"), Devices)!.Id);

    [Fact]
    public void Falls_back_to_unique_name_when_id_changed() =>
        Assert.Equal(Ids.Headphones, DeviceResolver.Resolve(new RoutingRule("a.exe", Ids.Hdmi, "auriculares"), Devices)!.Id);

    [Fact]
    public void Ambiguous_name_never_guesses()
    {
        var twins = new[] { new AudioDevice(Ids.Speakers, "USB Audio", true), new AudioDevice(Ids.Headphones, "USB Audio", false) };
        Assert.Null(DeviceResolver.Resolve(new RoutingRule("a.exe", Ids.Hdmi, "USB Audio"), twins));
    }
}

public class AppGrouperTests
{
    [Fact]
    public void Groups_sessions_per_executable()
    {
        var sessions = new FakeSessions()
            .Add(10, "chrome.exe", "Google Chrome", volume: 0.4f, muted: true)
            .Add(11, "chrome.exe", "Google Chrome", volume: 0.8f, muted: false, active: false)
            .Add(20, "nightcorestudio.exe", "Nightcore Studio", muted: true, active: false)
            .Sessions;

        var apps = AppGrouper.Group(sessions, (pid, _) => pid == 11 ? Ids.Headphones : null);

        Assert.Equal(2, apps.Count);
        var chrome = apps[0];
        Assert.Equal("chrome.exe", chrome.AppKey);
        Assert.Equal(new[] { 10, 11 }, chrome.ProcessIds);
        Assert.Equal(0.8f, chrome.Volume);
        Assert.False(chrome.IsMuted); // muted only if every session is muted
        Assert.True(chrome.IsActive);
        Assert.Equal(Ids.Headphones, chrome.PreferredDeviceId);
        Assert.True(apps[1].IsMuted);
    }

    [Fact]
    public void Active_apps_are_listed_first() =>
        Assert.Equal(
            "zzz.exe",
            AppGrouper.Group(new FakeSessions().Add(1, "aaa.exe", "Aaa", active: false).Add(2, "zzz.exe", "Zzz").Sessions, (_, _) => null)[0].AppKey);
}

public class RoutingEngineTests
{
    private readonly FakeDevices _devices = new();
    private readonly FakeSessions _sessions = new();
    private readonly FakeRouting _routing = new();
    private readonly MemoryRuleStore _store = new();

    private RoutingEngine CreateEngine() => new(_devices, _sessions, _routing, new RuleBook(_store));

    [Fact]
    public void Applies_remembered_rule_to_new_processes_once()
    {
        _store.Saved.Add(new RoutingRule("nightcorestudio.exe", Ids.Speakers, "Altavoces"));
        _sessions.Add(20, "nightcorestudio.exe", "Nightcore Studio");
        var engine = CreateEngine();

        var first = engine.Refresh();
        var second = engine.Refresh();

        Assert.Equal(new[] { "nightcorestudio.exe" }, first.AutoRouted);
        Assert.Empty(second.AutoRouted);
        Assert.Single(_routing.SetCalls);
        Assert.Equal((20, (string?)Ids.Speakers), _routing.SetCalls[0]);
    }

    [Fact]
    public void Reapplies_when_the_app_restarts_with_a_new_pid()
    {
        _store.Saved.Add(new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares"));
        _sessions.Add(10, "chrome.exe", "Chrome");
        var engine = CreateEngine();
        engine.Refresh();

        _sessions.Sessions.Clear();
        _sessions.Add(99, "chrome.exe", "Chrome");
        engine.Refresh();

        Assert.Equal(new[] { 10, 99 }, _routing.SetCalls.Select(c => c.Pid));
    }

    [Fact]
    public void Does_not_call_the_os_when_already_on_target()
    {
        _store.Saved.Add(new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares"));
        _routing.Preferred[10] = Ids.Headphones;
        _sessions.Add(10, "chrome.exe", "Chrome");

        var result = CreateEngine().Refresh();

        Assert.Empty(_routing.SetCalls);
        Assert.Empty(result.AutoRouted);
    }

    [Fact]
    public void Reports_rules_whose_device_is_disconnected()
    {
        _store.Saved.Add(new RoutingRule("chrome.exe", Ids.Hdmi, "Monitor HDMI"));
        _sessions.Add(10, "chrome.exe", "Chrome");

        var result = CreateEngine().Refresh();

        Assert.Equal(new[] { "chrome.exe" }, result.UnresolvedRules);
        Assert.Empty(_routing.SetCalls);
    }

    [Fact]
    public void Route_with_remember_persists_and_default_forgets()
    {
        _sessions.Add(10, "chrome.exe", "Chrome").Add(11, "chrome.exe", "Chrome");
        var engine = CreateEngine();
        var chrome = engine.Refresh().Apps.Single();
        var headphones = _devices.Devices[1];

        engine.Route(chrome, headphones, remember: true);
        Assert.Equal(2, _routing.SetCalls.Count);
        Assert.Equal("chrome.exe", Assert.Single(_store.Saved).AppKey);

        engine.Route(chrome, null, remember: true);
        Assert.Empty(_store.Saved);
        Assert.All(_routing.SetCalls.Skip(2), c => Assert.Null(c.DeviceId));
    }

    [Fact]
    public void Route_without_remember_removes_previous_rule()
    {
        _store.Saved.Add(new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares"));
        _sessions.Add(10, "chrome.exe", "Chrome");
        var engine = CreateEngine();
        var chrome = engine.Refresh().Apps.Single();

        engine.Route(chrome, _devices.Devices[0], remember: false);

        Assert.Empty(_store.Saved);
        Assert.Equal(Ids.Speakers, _routing.Preferred[10]);
    }

    [Fact]
    public void Unsupported_system_never_touches_routing()
    {
        _routing.IsSupported = false;
        _store.Saved.Add(new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares"));
        _sessions.Add(10, "chrome.exe", "Chrome");
        var engine = CreateEngine();

        var app = engine.Refresh().Apps.Single();

        Assert.Empty(_routing.SetCalls);
        Assert.Throws<NotSupportedException>(() => engine.Route(app, _devices.Devices[0], remember: false));
    }

    [Fact]
    public void Volume_is_clamped_and_applied_to_every_process()
    {
        _sessions.Add(10, "chrome.exe", "Chrome").Add(11, "chrome.exe", "Chrome");
        var engine = CreateEngine();
        var chrome = engine.Refresh().Apps.Single();

        engine.SetVolume(chrome, 3f);

        Assert.Equal(new[] { 10, 11 }, _sessions.VolumeCalls.Single().Pids);
        Assert.Equal(1f, _sessions.VolumeCalls.Single().Volume);
    }
}

public class RuleBookTests
{
    [Fact]
    public void Rejects_invalid_input()
    {
        var book = new RuleBook(new MemoryRuleStore());
        Assert.Throws<ArgumentException>(() => book.Remember(@"C:\x\chrome.exe", new AudioDevice(Ids.Speakers, "A", true)));
        Assert.Throws<ArgumentException>(() => book.Remember("chrome.exe", new AudioDevice("bad", "A", true)));
    }

    [Fact]
    public void Forget_of_unknown_app_does_not_write()
    {
        var store = new MemoryRuleStore();
        Assert.False(new RuleBook(store).Forget("nope.exe"));
        Assert.Equal(0, store.SaveCount);
    }
}
