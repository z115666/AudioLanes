using System.Globalization;
using AudioLanes.Core.Models;
using AudioLanes.Core.Persistence;
using AudioLanes.Core.Profiles;
using AudioLanes.Core.Routing;
using AudioLanes.Core.Settings;
using AudioLanes.Presentation.Localization;
using AudioLanes.Presentation.ViewModels;

namespace AudioLanes.Core.Tests;

public sealed class MicrophoneRoutingTests
{
    private readonly FakeDevices _devices = new();
    private readonly FakeSessions _sessions = new();
    private readonly FakeRouting _routing = new();
    private readonly MemoryRuleStore _store = new();

    private RoutingEngine Engine() => new(_devices, _sessions, _routing, new RuleBook(_store));

    [Fact]
    public void App_using_microphone_is_grouped_with_its_playback()
    {
        _sessions.Add(30, "discord.exe", "Discord").AddInput(30, "discord.exe", "Discord");

        var app = Engine().Refresh().Apps.Single();

        Assert.True(app.HasOutput);
        Assert.True(app.HasInput);
    }

    [Fact]
    public void Microphone_route_is_remembered_and_reapplied_on_restart()
    {
        _sessions.AddInput(30, "discord.exe", "Discord");
        var engine = Engine();
        var discord = engine.Refresh().Apps.Single();

        engine.Route(discord, _devices.Inputs[1], remember: true, AudioFlow.Input);
        Assert.Equal(AudioFlow.Input, Assert.Single(_store.Saved).Flow);

        _sessions.Sessions.Clear();
        _sessions.AddInput(77, "discord.exe", "Discord");
        var result = engine.Refresh();

        Assert.Equal(Ids.MicUsb, _routing.Preferences[(77, AudioFlow.Input)]);
        Assert.Equal(new[] { "discord.exe" }, result.AutoRouted);
        Assert.Equal(2, result.Inputs.Count);
    }

    [Fact]
    public void Output_device_cannot_be_used_as_microphone()
    {
        _sessions.AddInput(30, "discord.exe", "Discord");
        var engine = Engine();
        var discord = engine.Refresh().Apps.Single();

        Assert.Throws<ArgumentException>(() => engine.Route(discord, _devices.Devices[0], remember: false, AudioFlow.Input));
    }

    [Fact]
    public void Output_and_input_rules_coexist_for_the_same_app()
    {
        var book = new RuleBook(_store);
        book.Remember("discord.exe", _devices.Devices[1]);
        book.Remember("discord.exe", _devices.Inputs[0]);

        Assert.Equal(2, book.Rules.Count);
        Assert.True(book.Forget("discord.exe", AudioFlow.Input));
        Assert.Equal(AudioFlow.Output, Assert.Single(book.Rules).Flow);
    }
}

public sealed class ReconnectTests
{
    [Fact]
    public void Rule_is_reapplied_when_the_device_is_plugged_back_in()
    {
        var devices = new FakeDevices();
        var sessions = new FakeSessions().Add(10, "brave.exe", "Brave");
        var routing = new FakeRouting();
        var store = new MemoryRuleStore();
        store.Saved.Add(new RoutingRule("brave.exe", Ids.Headphones, "Auriculares"));
        var engine = new RoutingEngine(devices, sessions, routing, new RuleBook(store));

        engine.Refresh();
        var headphones = devices.Devices[1];
        devices.Devices.Remove(headphones);
        routing.Preferences[(10, AudioFlow.Output)] = null; // Windows falls back to the default device
        var unplugged = engine.Refresh();
        devices.Devices.Add(headphones);
        var plugged = engine.Refresh();

        Assert.Equal(new[] { "brave.exe" }, unplugged.UnresolvedRules);
        Assert.Equal(new[] { "brave.exe" }, plugged.AutoRouted);
        Assert.Equal(Ids.Headphones, routing.Preferred[10]);
    }
}

public sealed class ProfileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "audiolanes-prof-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private string File(string name) => Path.Combine(_dir, name);

    [Fact]
    public void Profiles_round_trip_with_both_flows()
    {
        var store = new JsonProfileStore(File("profiles.json"));
        store.Save([new Profile("Gaming", [
            new RoutingRule("game.exe", Ids.Headphones, "Auriculares"),
            new RoutingRule("discord.exe", Ids.MicHeadset, "Micrófono Arctis", AudioFlow.Input)])]);

        var loaded = Assert.Single(store.Load());

        Assert.Equal("Gaming", loaded.Name);
        Assert.Contains(loaded.Rules, r => r.Flow == AudioFlow.Input);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\u0001name")]
    [InlineData("a name that is far too long for a profile name xx")]
    public void Invalid_profile_names_are_rejected(string name) => Assert.False(JsonProfileStore.IsValidName(name));

    [Fact]
    public void Applying_a_profile_resets_apps_outside_it()
    {
        var devices = new FakeDevices();
        var sessions = new FakeSessions().Add(10, "brave.exe", "Brave").Add(20, "game.exe", "Game");
        var routing = new FakeRouting();
        var store = new MemoryRuleStore();
        store.Saved.Add(new RoutingRule("brave.exe", Ids.Headphones, "Auriculares"));
        var engine = new RoutingEngine(devices, sessions, routing, new RuleBook(store));
        var apps = engine.Refresh().Apps;

        engine.ApplyRules([new RoutingRule("game.exe", Ids.Speakers, "Altavoces")], apps);
        engine.Refresh();

        Assert.Null(routing.Preferred[10]);
        Assert.Equal(Ids.Speakers, routing.Preferred[20]);
        Assert.Equal("game.exe", Assert.Single(store.Saved).AppKey);
    }

    [Fact]
    public async Task Save_and_apply_profile_from_the_view_model()
    {
        var devices = new FakeDevices();
        var sessions = new FakeSessions().Add(10, "brave.exe", "Brave");
        var routing = new FakeRouting();
        var rules = new MemoryRuleStore();
        rules.Saved.Add(new RoutingRule("brave.exe", Ids.Headphones, "Auriculares"));
        var engine = new RoutingEngine(devices, sessions, routing, new RuleBook(rules));
        var vm = new MainViewModel(engine, new FakePrompts(true, "Música"), new Strings(new CultureInfo("es-ES")),
            profileStore: new JsonProfileStore(File("profiles.json")));
        await vm.RefreshAsync();

        await vm.SaveProfileAsync();
        Assert.Equal("Música", Assert.Single(vm.ProfileNames));

        rules.Saved.Clear();
        await vm.ApplyProfileByNumberAsync(1);
        Assert.Equal("Perfil «Música» aplicado", vm.StatusMessage);
        Assert.Equal(Ids.Headphones, Assert.Single(rules.Saved).DeviceId);
    }

    [Fact]
    public void Settings_round_trip_and_default()
    {
        var store = new JsonSettingsStore(File("settings.json"));
        Assert.Equal(new AppSettings(), store.Load());

        store.Save(new AppSettings(CloseToTray: false, StartWithWindows: true, ShowLevelMeters: false));
        Assert.Equal(new AppSettings(false, true, false), store.Load());
    }
}

public sealed class RuleSchemaTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "audiolanes-schema-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Version1_files_load_as_output_rules_and_unknown_flows_are_dropped()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rules.json");
        System.IO.File.WriteAllText(path, $$"""
        { "schemaVersion": 1, "rules": [ { "app": "brave.exe", "deviceId": "{{Ids.Headphones}}", "deviceName": "Auriculares" } ] }
        """);
        Assert.Equal(AudioFlow.Output, Assert.Single(new JsonRuleStore(path).Load()).Flow);

        System.IO.File.WriteAllText(path, $$"""
        { "schemaVersion": 2, "rules": [
          { "app": "discord.exe", "deviceId": "{{Ids.MicUsb}}", "deviceName": "USB", "flow": "input" },
          { "app": "x.exe", "deviceId": "{{Ids.MicUsb}}", "deviceName": "USB", "flow": "sideways" } ] }
        """);
        Assert.Equal(AudioFlow.Input, Assert.Single(new JsonRuleStore(path).Load()).Flow);
    }
}

public sealed class MeterTests
{
    [Fact]
    public async Task Level_meters_follow_the_loudest_process_of_each_app()
    {
        var sessions = new FakeSessions().Add(10, "brave.exe", "Brave").Add(11, "brave.exe", "Brave");
        sessions.Peaks[10] = 0.2f;
        sessions.Peaks[11] = 0.7f;
        var engine = new RoutingEngine(new FakeDevices(), sessions, new FakeRouting(), new RuleBook(new MemoryRuleStore()));
        var vm = new MainViewModel(engine, new FakePrompts(true), new Strings(new CultureInfo("es-ES")));
        await vm.RefreshAsync();

        await vm.UpdatePeaksAsync();

        Assert.Equal(70, vm.Apps.Single().Peak);
    }
}
