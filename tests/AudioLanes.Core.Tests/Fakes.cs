using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Presentation;

namespace AudioLanes.Core.Tests;

internal static class Ids
{
    public const string Speakers = "{0.0.0.00000000}.{11111111-1111-1111-1111-111111111111}";
    public const string Headphones = "{0.0.0.00000000}.{22222222-2222-2222-2222-222222222222}";
    public const string Hdmi = "{0.0.0.00000000}.{33333333-3333-3333-3333-333333333333}";
}

internal sealed class FakeDevices : IAudioDeviceService
{
    public List<AudioDevice> Devices { get; } =
    [
        new(Ids.Speakers, "Altavoces", true),
        new(Ids.Headphones, "Auriculares", false),
    ];

    public IReadOnlyList<AudioDevice> GetOutputDevices() => Devices.ToArray();
}

internal sealed class FakeSessions : IAudioSessionService
{
    public List<AudioSessionInfo> Sessions { get; } = [];

    public List<(int[] Pids, float Volume)> VolumeCalls { get; } = [];

    public List<(int[] Pids, bool Muted)> MuteCalls { get; } = [];

    public IReadOnlyList<AudioSessionInfo> GetSessions() => Sessions.ToArray();

    public void SetVolume(IReadOnlyCollection<int> processIds, float volume) => VolumeCalls.Add((processIds.ToArray(), volume));

    public void SetMute(IReadOnlyCollection<int> processIds, bool muted) => MuteCalls.Add((processIds.ToArray(), muted));

    public FakeSessions Add(int pid, string exe, string name, string endpoint = Ids.Speakers, float volume = 1f, bool muted = false, bool active = true)
    {
        Sessions.Add(new AudioSessionInfo(pid, exe, name, endpoint, volume, muted, active));
        return this;
    }
}

internal sealed class FakeRouting : IAudioRoutingService
{
    public bool IsSupported { get; set; } = true;

    public Dictionary<int, string?> Preferred { get; } = [];

    public List<(int Pid, string? DeviceId)> SetCalls { get; } = [];

    public string? GetPreferredDevice(int processId) => Preferred.TryGetValue(processId, out var id) ? id : null;

    public void SetPreferredDevice(int processId, string? deviceId)
    {
        SetCalls.Add((processId, deviceId));
        Preferred[processId] = deviceId;
    }
}

internal sealed class MemoryRuleStore : IRuleStore
{
    public List<RoutingRule> Saved { get; private set; } = [];

    public int SaveCount { get; private set; }

    public IReadOnlyList<RoutingRule> Load() => Saved.ToArray();

    public void Save(IReadOnlyList<RoutingRule> rules)
    {
        Saved = rules.ToList();
        SaveCount++;
    }
}

internal sealed class FakePrompts(bool answer) : IUserPrompts
{
    public int Calls { get; private set; }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        Calls++;
        return Task.FromResult(answer);
    }
}

internal sealed class ManualTime : TimeProvider
{
    private DateTimeOffset _now = new(2026, 11, 23, 20, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
