using System.Text.Json;
using System.Text.Json.Serialization;

namespace AudioLanes.Core.Updates;

/// <summary>Parses and validates latest.json. Only call on bytes whose signature was verified.</summary>
public static class UpdateManifest
{
    public const int MaxManifestBytes = 64 * 1024;
    public const int MaxNotesLength = 4000;

    public static UpdateInfo Parse(ReadOnlySpan<byte> json, IReadOnlySet<string> allowedHosts)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);
        if (json.Length is 0 or > MaxManifestBytes)
        {
            throw Invalid("size");
        }

        ManifestDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, ManifestJsonContext.Default.ManifestDto);
        }
        catch (JsonException ex)
        {
            throw new UpdateException(UpdateError.ManifestInvalid, "Manifest is not valid JSON.", ex);
        }

        if (dto is null || dto.SchemaVersion != 1)
        {
            throw Invalid("schemaVersion");
        }

        if (!SemVersion.TryParse(dto.Version, out var version))
        {
            throw Invalid("version");
        }

        if (!Uri.TryCreate(dto.Url, UriKind.Absolute, out var url)
            || url.Scheme != Uri.UriSchemeHttps
            || !allowedHosts.Contains(url.Host)
            || !string.IsNullOrEmpty(url.UserInfo))
        {
            throw new UpdateException(UpdateError.UntrustedHost, "Package URL is not an allowed HTTPS host.");
        }

        if (dto.Sha256 is not { Length: 64 } || !dto.Sha256.All(char.IsAsciiHexDigit))
        {
            throw Invalid("sha256");
        }

        if (dto.Size <= 0)
        {
            throw Invalid("size");
        }

        // Release notes are display-only text: keep line breaks, drop other control characters, cap length.
        var notes = new string((dto.Notes ?? string.Empty)
            .Where(c => !char.IsControl(c) || c == '\n')
            .Take(MaxNotesLength)
            .ToArray());

        return new UpdateInfo(version, url, dto.Sha256.ToLowerInvariant(), dto.Size, notes);
    }

    private static UpdateException Invalid(string field) =>
        new(UpdateError.ManifestInvalid, $"Manifest field '{field}' is invalid.");

    internal sealed class ManifestDto
    {
        public int SchemaVersion { get; set; }

        public string? Version { get; set; }

        public string? Url { get; set; }

        public string? Sha256 { get; set; }

        public long Size { get; set; }

        public string? Notes { get; set; }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, MaxDepth = 4)]
[JsonSerializable(typeof(UpdateManifest.ManifestDto))]
internal sealed partial class ManifestJsonContext : JsonSerializerContext
{
}
