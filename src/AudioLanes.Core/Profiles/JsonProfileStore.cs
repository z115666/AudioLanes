using System.Text.Json;
using System.Text.Json.Serialization;
using AudioLanes.Core.Models;
using AudioLanes.Core.Persistence;
using AudioLanes.Core.Validation;

namespace AudioLanes.Core.Profiles;

/// <summary>
/// Stores profiles in <c>%LOCALAPPDATA%\AudioLanes\profiles.json</c> with the same guarantees as
/// the rule store: atomic write, <c>.bak</c> fallback and strict validation of everything read.
/// </summary>
public sealed class JsonProfileStore
{
    public const int MaxProfiles = 20;
    public const int MaxNameLength = 40;
    public const long MaxFileBytes = 512 * 1024;

    private readonly string _path;

    public JsonProfileStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLanes", "profiles.json");

    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= MaxNameLength && InputValidator.IsValidName(name);

    public IReadOnlyList<Profile> Load() => TryRead(_path) ?? TryRead(_path + ".bak") ?? [];

    public void Save(IReadOnlyList<Profile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        if (profiles.Count > MaxProfiles)
        {
            throw new InvalidOperationException($"Too many profiles (max {MaxProfiles}).");
        }

        var doc = new ProfilesDocument
        {
            SchemaVersion = 1,
            Profiles = profiles.Where(p => IsValidName(p.Name)).Select(p => new ProfileDto
            {
                Name = p.Name.Trim(),
                Rules = JsonRuleStore.Sanitize(p.Rules.Select(ToDto)).Select(ToDto).ToList(),
            }).ToList(),
        };

        AtomicFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(doc, ProfilesJsonContext.Default.ProfilesDocument));
    }

    private static JsonRuleStore.RuleDto ToDto(RoutingRule r) => new()
    {
        App = r.AppKey,
        DeviceId = r.DeviceId,
        DeviceName = r.DeviceName,
        Flow = r.Flow == AudioFlow.Input ? "input" : "output",
    };

    private static Profile[]? TryRead(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxFileBytes)
            {
                return null;
            }

            using var stream = info.OpenRead();
            var doc = JsonSerializer.Deserialize(stream, ProfilesJsonContext.Default.ProfilesDocument);
            if (doc?.SchemaVersion != 1 || doc.Profiles is null)
            {
                return null;
            }

            return doc.Profiles
                .Where(p => p is not null && IsValidName(p.Name))
                .Take(MaxProfiles)
                .GroupBy(p => p.Name!.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new Profile(g.Key, JsonRuleStore.Sanitize(g.Last().Rules ?? [])))
                .ToArray();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal sealed class ProfilesDocument
    {
        public int SchemaVersion { get; set; }

        public List<ProfileDto>? Profiles { get; set; }
    }

    internal sealed class ProfileDto
    {
        public string? Name { get; set; }

        public List<JsonRuleStore.RuleDto>? Rules { get; set; }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, MaxDepth = 8)]
[JsonSerializable(typeof(JsonProfileStore.ProfilesDocument))]
internal sealed partial class ProfilesJsonContext : JsonSerializerContext
{
}
