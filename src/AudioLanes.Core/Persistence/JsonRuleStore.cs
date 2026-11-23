using System.Text.Json;
using System.Text.Json.Serialization;
using AudioLanes.Core.Abstractions;
using AudioLanes.Core.Models;
using AudioLanes.Core.Validation;

namespace AudioLanes.Core.Persistence;

/// <summary>
/// Stores rules as JSON in the user's profile.
/// <list type="bullet">
/// <item>Atomic writes (temp file + replace) so a crash never leaves a half-written file.</item>
/// <item>The previous version is kept as <c>.bak</c> and used automatically if the main file is corrupt (rollback).</item>
/// <item>Size, count and per-field validation: untrusted content is never used as-is.</item>
/// </list>
/// </summary>
public sealed class JsonRuleStore : IRuleStore
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxRules = 500;
    public const long MaxFileBytes = 256 * 1024;

    private readonly string _path;

    public JsonRuleStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    /// <summary>Default location: <c>%LOCALAPPDATA%\AudioLanes\rules.json</c>.</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLanes", "rules.json");

    public string FilePath => _path;

    public string BackupPath => _path + ".bak";

    public IReadOnlyList<RoutingRule> Load()
    {
        return TryRead(_path) ?? TryRead(BackupPath) ?? [];
    }

    public void Save(IReadOnlyList<RoutingRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var valid = Sanitize(rules.Select(r => new RuleDto { App = r.AppKey, DeviceId = r.DeviceId, DeviceName = r.DeviceName }));
        if (valid.Count > MaxRules)
        {
            throw new InvalidOperationException($"Too many rules (max {MaxRules}).");
        }

        var document = new RulesDocument { SchemaVersion = CurrentSchemaVersion, Rules = valid.Select(ToDto).ToList() };
        var json = JsonSerializer.SerializeToUtf8Bytes(document, RulesJsonContext.Default.RulesDocument);

        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(_path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(json);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(_path))
            {
                File.Replace(temp, _path, BackupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temp, _path);
            }
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    private static IReadOnlyList<RoutingRule>? TryRead(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxFileBytes)
            {
                return null;
            }

            using var stream = info.OpenRead();
            var document = JsonSerializer.Deserialize(stream, RulesJsonContext.Default.RulesDocument);
            if (document is null || document.SchemaVersion is < 1 or > CurrentSchemaVersion || document.Rules is null)
            {
                return null;
            }

            return Sanitize(document.Rules.Take(MaxRules));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Keeps only well-formed entries; later duplicates of the same app win.</summary>
    internal static IReadOnlyList<RoutingRule> Sanitize(IEnumerable<RuleDto> items)
    {
        var result = new Dictionary<string, RoutingRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (item is null
                || !InputValidator.IsValidAppKey(item.App)
                || !InputValidator.IsValidDeviceId(item.DeviceId)
                || !InputValidator.IsValidName(item.DeviceName))
            {
                continue;
            }

            var key = item.App!.ToLowerInvariant();
            result[key] = new RoutingRule(key, item.DeviceId!, item.DeviceName!);
        }

        return result.Values.ToArray();
    }

    private static RuleDto ToDto(RoutingRule r) => new() { App = r.AppKey, DeviceId = r.DeviceId, DeviceName = r.DeviceName };

    internal sealed class RulesDocument
    {
        public int SchemaVersion { get; set; }

        public List<RuleDto>? Rules { get; set; }
    }

    internal sealed class RuleDto
    {
        public string? App { get; set; }

        public string? DeviceId { get; set; }

        public string? DeviceName { get; set; }
    }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    MaxDepth = 8)]
[JsonSerializable(typeof(JsonRuleStore.RulesDocument))]
internal sealed partial class RulesJsonContext : JsonSerializerContext
{
}
