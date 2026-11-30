using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Presentation;

namespace AudioLanes.Core.Tests;

internal static class Ids
{
    public const string Speakers = "{0.0.0.00000000}.{11111111-1111-1111-1111-111111111111}";
    public const string Headphones = "{0.0.0.00000000}.{22222222-2222-2222-2222-222222222222}";
    public const string Hdmi = "{0.0.0.00000000}.{33333333-3333-3333-3333-333333333333}";
    public const string MicHeadset = "{0.0.1.00000000}.{44444444-4444-4444-4444-444444444444}";
    public const string MicUsb = "{0.0.1.00000000}.{55555555-5555-5555-5555-555555555555}";
}

internal sealed class FakeDevices : IAudioDeviceService
{
    public List<AudioDevice> Devices { get; } =
    [
        new(Ids.Speakers, "Altavoces", true),
        new(Ids.Headphones, "Auriculares", false),
    ];

    public List<AudioDevice> Inputs { get; } =
    [
        new(Ids.MicHeadset, "Micrófono Arctis", true, AudioFlow.Input),
        new(Ids.MicUsb, "Micrófono USB", false, AudioFlow.Input),
    ];

    public IReadOnlyList<AudioDevice> GetOutputDevices() => Devices.ToArray();

    public IReadOnlyList<AudioDevice> GetInputDevices() => Inputs.ToArray();
}

internal sealed class FakeSessions : IAudioSessionService
{
    public List<AudioSessionInfo> Sessions { get; } = [];

    public List<(int[] Pids, float Volume)> VolumeCalls { get; } = [];

    public List<(int[] Pids, bool Muted)> MuteCalls { get; } = [];

    public Dictionary<int, float> Peaks { get; } = [];

    public IReadOnlyList<AudioSessionInfo> GetSessions() => Sessions.ToArray();

    public IReadOnlyDictionary<int, float> GetPeaks() => Peaks;

    public void SetVolume(IReadOnlyCollection<int> processIds, float volume) => VolumeCalls.Add((processIds.ToArray(), volume));

    public void SetMute(IReadOnlyCollection<int> processIds, bool muted) => MuteCalls.Add((processIds.ToArray(), muted));

    public FakeSessions Add(int pid, string exe, string name, string endpoint = Ids.Speakers, float volume = 1f, bool muted = false, bool active = true)
    {
        Sessions.Add(new AudioSessionInfo(pid, exe, name, endpoint, volume, muted, active));
        return this;
    }

    public FakeSessions AddInput(int pid, string exe, string name, string endpoint = Ids.MicHeadset)
    {
        Sessions.Add(new AudioSessionInfo(pid, exe, name, endpoint, 1f, false, true, AudioFlow.Input));
        return this;
    }
}

internal sealed class FakeRouting : IAudioRoutingService
{
    public bool IsSupported { get; set; } = true;

    public Dictionary<(int Pid, AudioFlow Flow), string?> Preferences { get; } = [];

    /// <summary>Output preferences by pid (shortcut used by most tests).</summary>
    public PreferredView Preferred => new(Preferences);

    public List<(int Pid, string? DeviceId)> SetCalls { get; } = [];

    public List<(int Pid, string? DeviceId, AudioFlow Flow)> AllSetCalls { get; } = [];

    public string? GetPreferredDevice(int processId, AudioFlow flow = AudioFlow.Output) =>
        Preferences.TryGetValue((processId, flow), out var id) ? id : null;

    public void SetPreferredDevice(int processId, string? deviceId, AudioFlow flow = AudioFlow.Output)
    {
        if (flow == AudioFlow.Output)
        {
            SetCalls.Add((processId, deviceId));
        }

        AllSetCalls.Add((processId, deviceId, flow));
        Preferences[(processId, flow)] = deviceId;
    }

    internal sealed class PreferredView(Dictionary<(int Pid, AudioFlow Flow), string?> map)
    {
        public string? this[int pid]
        {
            get => map[(pid, AudioFlow.Output)];
            set => map[(pid, AudioFlow.Output)] = value;
        }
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

internal sealed class FakePrompts(bool answer, string? text = null) : IUserPrompts
{
    public int Calls { get; private set; }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        Calls++;
        return Task.FromResult(answer);
    }

    public Task<string?> PromptTextAsync(string title, string message, string initialText, string confirmText, string cancelText)
    {
        Calls++;
        return Task.FromResult(text);
    }
}

internal sealed class ManualTime : TimeProvider
{
    private DateTimeOffset _now = new(2026, 11, 23, 20, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
