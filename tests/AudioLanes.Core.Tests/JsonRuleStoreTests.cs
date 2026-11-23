using AudioLanes.Core.Models;
using AudioLanes.Core.Persistence;

namespace AudioLanes.Core.Tests;

public sealed class JsonRuleStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "audiolanes-tests-" + Guid.NewGuid().ToString("N"));

    private string RulesPath => Path.Combine(_dir, "rules.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_loads_empty() => Assert.Empty(new JsonRuleStore(RulesPath).Load());

    [Fact]
    public void Round_trips_rules_and_leaves_no_temp_files()
    {
        var store = new JsonRuleStore(RulesPath);
        store.Save([new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares")]);
        store.Save([new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares"), new RoutingRule("nightcorestudio.exe", Ids.Speakers, "Altavoces")]);

        var loaded = new JsonRuleStore(RulesPath).Load();

        Assert.Equal(2, loaded.Count);
        Assert.True(File.Exists(store.BackupPath)); // previous version kept for rollback
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void Corrupt_file_falls_back_to_backup()
    {
        var store = new JsonRuleStore(RulesPath);
        store.Save([new RoutingRule("chrome.exe", Ids.Headphones, "Auriculares")]);
        store.Save([new RoutingRule("vlc.exe", Ids.Speakers, "Altavoces")]);
        File.WriteAllText(RulesPath, "{ this is not json");

        var loaded = store.Load();

        Assert.Equal("chrome.exe", Assert.Single(loaded).AppKey);
    }

    [Fact]
    public void Invalid_entries_are_dropped()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(RulesPath, $$"""
        {
          "schemaVersion": 1,
          "rules": [
            { "app": "chrome.exe", "deviceId": "{{Ids.Headphones}}", "deviceName": "Auriculares" },
            { "app": "C:\\evil\\x.exe", "deviceId": "{{Ids.Speakers}}", "deviceName": "A" },
            { "app": "vlc.exe", "deviceId": "not-an-id", "deviceName": "A" },
            { "app": "vlc.exe" },
            null
          ]
        }
        """);

        Assert.Equal("chrome.exe", Assert.Single(new JsonRuleStore(RulesPath).Load()).AppKey);
    }

    [Fact]
    public void Unknown_schema_version_is_ignored()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(RulesPath, """{ "schemaVersion": 99, "rules": [] }""");
        Assert.Empty(new JsonRuleStore(RulesPath).Load());
    }

    [Fact]
    public void Oversized_file_is_ignored()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(RulesPath, new string(' ', (int)JsonRuleStore.MaxFileBytes + 1));
        Assert.Empty(new JsonRuleStore(RulesPath).Load());
    }

    [Fact]
    public void Deeply_nested_json_is_rejected()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(RulesPath, """{ "schemaVersion": 1, "rules": [ { "app": [[[[[[[[[[1]]]]]]]]]] } ] }""");
        Assert.Empty(new JsonRuleStore(RulesPath).Load());
    }
}
