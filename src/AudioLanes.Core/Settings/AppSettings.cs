using System.Text.Json;
using System.Text.Json.Serialization;
using AudioLanes.Core.Persistence;

namespace AudioLanes.Core.Settings;

/// <summary>User preferences.</summary>
/// <param name="CloseToTray">Closing the window keeps AudioLanes running in the notification area.</param>
/// <param name="StartWithWindows">Start minimised to the notification area when signing in.</param>
/// <param name="ShowLevelMeters">Show live level meters (costs a little CPU while the window is visible).</param>
public sealed record AppSettings(bool CloseToTray = true, bool StartWithWindows = false, bool ShowLevelMeters = true);

/// <summary>Stores <see cref="AppSettings"/> in <c>%LOCALAPPDATA%\AudioLanes\settings.json</c>.</summary>
public sealed class JsonSettingsStore
{
    private readonly string _path;

    public JsonSettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLanes", "settings.json");

    public AppSettings Load()
    {
        foreach (var candidate in new[] { _path, _path + ".bak" })
        {
            try
            {
                var info = new FileInfo(candidate);
                if (!info.Exists || info.Length > 16 * 1024)
                {
                    continue;
                }

                using var stream = info.OpenRead();
                var dto = JsonSerializer.Deserialize(stream, SettingsJsonContext.Default.SettingsDto);
                if (dto?.SchemaVersion == 1)
                {
                    return new AppSettings(dto.CloseToTray ?? true, dto.StartWithWindows ?? false, dto.ShowLevelMeters ?? true);
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
            }
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var dto = new SettingsDto
        {
            SchemaVersion = 1,
            CloseToTray = settings.CloseToTray,
            StartWithWindows = settings.StartWithWindows,
            ShowLevelMeters = settings.ShowLevelMeters,
        };
        AtomicFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(dto, SettingsJsonContext.Default.SettingsDto));
    }

    internal sealed class SettingsDto
    {
        public int SchemaVersion { get; set; }

        public bool? CloseToTray { get; set; }

        public bool? StartWithWindows { get; set; }

        public bool? ShowLevelMeters { get; set; }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, MaxDepth = 4)]
[JsonSerializable(typeof(JsonSettingsStore.SettingsDto))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext
{
}
