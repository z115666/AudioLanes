using System.Text.RegularExpressions;

namespace AudioLanes.Core.Validation;

/// <summary>
/// Allow-list validation for every value that crosses a trust boundary
/// (OS data, persisted JSON, UI input).
/// </summary>
public static partial class InputValidator
{
    /// <summary>Maximum accepted length for an endpoint id.</summary>
    public const int MaxDeviceIdLength = 128;

    /// <summary>Maximum accepted length for a friendly name.</summary>
    public const int MaxNameLength = 256;

    /// <summary>Maximum accepted length for an executable file name.</summary>
    public const int MaxAppKeyLength = 260;

    // MMDevice endpoint ids look like {0.0.0.00000000}.{xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx}
    [GeneratedRegex(@"^\{[0-9]+\.[0-9]+\.[0-9]+\.[0-9A-Fa-f]{8}\}\.\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}\z",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex DeviceIdRegex();

    // A bare file name ending in .exe, no path separators or reserved characters.
    [GeneratedRegex(@"^[^\\/:*?""<>|\x00-\x1F]+\.exe\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 250)]
    private static partial Regex AppKeyRegex();

    public static bool IsValidDeviceId(string? value) =>
        !string.IsNullOrEmpty(value) && value.Length <= MaxDeviceIdLength && DeviceIdRegex().IsMatch(value);

    public static bool IsValidAppKey(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= MaxAppKeyLength && AppKeyRegex().IsMatch(value);

    public static bool IsValidName(string? value) =>
        value is not null && value.Length <= MaxNameLength && !value.Any(char.IsControl);

    /// <summary>Normalises an executable name or path to the key used for rules.</summary>
    public static string NormalizeAppKey(string executableNameOrPath)
    {
        ArgumentNullException.ThrowIfNull(executableNameOrPath);
        var name = executableNameOrPath.Trim();
        var slash = name.LastIndexOfAny(['\\', '/']);
        if (slash >= 0)
        {
            name = name[(slash + 1)..];
        }

        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            name += ".exe";
        }

        return name.ToLowerInvariant();
    }

    /// <summary>Clamps a volume to the 0..1 range, mapping NaN to 0.</summary>
    public static float ClampVolume(float value) =>
        float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 1f);
}
