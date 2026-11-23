using System.Text;
using AudioLanes.Core.Validation;

namespace AudioLanes.Windows;

/// <summary>Normalises strings coming from the OS before they reach the UI.</summary>
internal static class TextSanitizer
{
    public static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var builder = new StringBuilder(Math.Min(value.Length, InputValidator.MaxNameLength));
        foreach (var c in value)
        {
            if (builder.Length >= InputValidator.MaxNameLength)
            {
                break;
            }

            if (!char.IsControl(c))
            {
                builder.Append(c);
            }
        }

        var cleaned = builder.ToString().Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }
}
