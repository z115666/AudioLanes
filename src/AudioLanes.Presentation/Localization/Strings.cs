using System.Globalization;

namespace AudioLanes.Presentation.Localization;

/// <summary>
/// Messages produced by view models (static UI text lives in the app's .resw files).
/// Spanish when the UI culture is Spanish, English otherwise.
/// </summary>
public sealed class Strings
{
    private static readonly Dictionary<string, string> Es = new(StringComparer.Ordinal)
    {
        ["DefaultDevice"] = "Predeterminado del sistema",
        ["DefaultDeviceNamed"] = "Predeterminado ({0})",
        ["Ready"] = "Listo",
        ["Routed"] = "{0} → {1}",
        ["RoutedDefault"] = "{0} vuelve a la salida predeterminada",
        ["AutoRouted"] = "Regla aplicada: {0}",
        ["Unresolved"] = "Dispositivo no conectado para: {0}",
        ["RouteFailed"] = "No se pudo cambiar la salida de {0}",
        ["VolumeFailed"] = "No se pudo cambiar el volumen de {0}",
        ["RefreshFailed"] = "No se pudo leer el estado del audio",
        ["NotSupported"] = "Este Windows no permite elegir salida por aplicación (requiere Windows 10 1803 o posterior)",
        ["ResetTitle"] = "Restablecer todo",
        ["ResetMessage"] = "Todas las aplicaciones volverán a la salida predeterminada y se borrarán las reglas guardadas.",
        ["ResetConfirm"] = "Restablecer",
        ["Cancel"] = "Cancelar",
        ["ResetDone"] = "Todas las aplicaciones usan la salida predeterminada",
        ["AppsCount"] = "{0} aplicaciones con audio",
    };

    private static readonly Dictionary<string, string> En = new(StringComparer.Ordinal)
    {
        ["DefaultDevice"] = "System default",
        ["DefaultDeviceNamed"] = "Default ({0})",
        ["Ready"] = "Ready",
        ["Routed"] = "{0} → {1}",
        ["RoutedDefault"] = "{0} is back on the default output",
        ["AutoRouted"] = "Rule applied: {0}",
        ["Unresolved"] = "Device not connected for: {0}",
        ["RouteFailed"] = "Could not change the output of {0}",
        ["VolumeFailed"] = "Could not change the volume of {0}",
        ["RefreshFailed"] = "Could not read the audio state",
        ["NotSupported"] = "This Windows version does not support per-app output (requires Windows 10 1803 or later)",
        ["ResetTitle"] = "Reset everything",
        ["ResetMessage"] = "Every app will go back to the default output and saved rules will be deleted.",
        ["ResetConfirm"] = "Reset",
        ["Cancel"] = "Cancel",
        ["ResetDone"] = "All apps use the default output",
        ["AppsCount"] = "{0} apps playing audio",
    };

    private readonly Dictionary<string, string> _table;
    private readonly CultureInfo _culture;

    public Strings(CultureInfo culture)
    {
        _culture = culture ?? throw new ArgumentNullException(nameof(culture));
        _table = culture.TwoLetterISOLanguageName == "es" ? Es : En;
    }

    public static Strings Current => new(CultureInfo.CurrentUICulture);

    public string this[string key] => _table.TryGetValue(key, out var value) ? value : key;

    public string Format(string key, params object[] args) => string.Format(_culture, this[key], args);

    internal static IEnumerable<string> MissingTranslations() =>
        Es.Keys.Except(En.Keys).Concat(En.Keys.Except(Es.Keys));
}
