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
        ["TrayOpen"] = "Abrir AudioLanes",
        ["TrayExit"] = "Salir",
        ["TrayProfiles"] = "Perfiles",
        ["TrayTooltip"] = "AudioLanes",
        ["ProfilesNone"] = "Aún no hay perfiles",
        ["ProfileSaveCurrent"] = "Guardar configuración actual como perfil…",
        ["ProfileDeleteMenu"] = "Eliminar perfil",
        ["HotkeyHint"] = "Ctrl+Alt+{0}",
        ["HotkeysUnavailable"] = "Algunos atajos Ctrl+Alt+número ya los usa otra aplicación",
        ["DefaultInput"] = "Micrófono predeterminado",
        ["DefaultInputNamed"] = "Predeterminado ({0})",
        ["RoutedInput"] = "{0} usa el micrófono {1}",
        ["RoutedInputDefault"] = "{0} vuelve al micrófono predeterminado",
        ["ProfileSaveTitle"] = "Guardar perfil",
        ["ProfileSaveMessage"] = "Nombre del perfil (por ejemplo, Gaming o Trabajo). Guarda las salidas y micrófonos recordados ahora mismo.",
        ["Save"] = "Guardar",
        ["Delete"] = "Eliminar",
        ["ProfileInvalidName"] = "Nombre de perfil no válido (máximo 40 caracteres)",
        ["ProfileLimit"] = "Máximo {0} perfiles",
        ["ProfileSaved"] = "Perfil «{0}» guardado ({1} reglas)",
        ["ProfileApplied"] = "Perfil «{0}» aplicado",
        ["ProfileDeleteTitle"] = "Eliminar perfil",
        ["ProfileDeleteMessage"] = "¿Eliminar el perfil «{0}»? Las reglas activas no cambian.",
        ["ProfileDeleted"] = "Perfil «{0}» eliminado",
        ["StartupFailed"] = "Windows no permitió cambiar el inicio automático (revisa Configuración › Aplicaciones › Inicio)",
        ["SettingsSaveFailed"] = "No se pudo guardar la configuración",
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
        ["VersionLabel"] = "Versión {0}",
        ["UpdateAvailable"] = "Nueva versión {0} disponible",
        ["UpToDate"] = "Tienes la última versión ({0})",
        ["Downloading"] = "Descargando la versión {0}…",
        ["Installing"] = "Instalando la versión {0}. AudioLanes se reiniciará.",
        ["UpdateRolledBack"] = "La versión {0} no arrancó correctamente y se ha vuelto a la anterior",
        ["UpdateNetwork"] = "No se pudo conectar con el servidor de actualizaciones",
        ["UpdateTampered"] = "La actualización no superó la verificación de seguridad y se ha descartado",
        ["UpdateNotConfigured"] = "Las actualizaciones no están configuradas en esta compilación",
        ["UpdateInstallFailed"] = "No se pudo instalar la actualización",
        ["UpdateInstallLocation"] = "No se puede actualizar desde esta carpeta. Reinstala AudioLanes con su instalador",
        ["UpdateElevationCancelled"] = "Actualización cancelada: hace falta aceptar el permiso de administrador",
    };

    private static readonly Dictionary<string, string> En = new(StringComparer.Ordinal)
    {
        ["DefaultDevice"] = "System default",
        ["TrayOpen"] = "Open AudioLanes",
        ["TrayExit"] = "Exit",
        ["TrayProfiles"] = "Profiles",
        ["TrayTooltip"] = "AudioLanes",
        ["ProfilesNone"] = "No profiles yet",
        ["ProfileSaveCurrent"] = "Save current setup as profile…",
        ["ProfileDeleteMenu"] = "Delete profile",
        ["HotkeyHint"] = "Ctrl+Alt+{0}",
        ["HotkeysUnavailable"] = "Some Ctrl+Alt+number shortcuts are already used by another app",
        ["DefaultInput"] = "Default microphone",
        ["DefaultInputNamed"] = "Default ({0})",
        ["RoutedInput"] = "{0} uses microphone {1}",
        ["RoutedInputDefault"] = "{0} is back on the default microphone",
        ["ProfileSaveTitle"] = "Save profile",
        ["ProfileSaveMessage"] = "Profile name (e.g. Gaming or Work). Saves the outputs and microphones remembered right now.",
        ["Save"] = "Save",
        ["Delete"] = "Delete",
        ["ProfileInvalidName"] = "Invalid profile name (40 characters max)",
        ["ProfileLimit"] = "Up to {0} profiles",
        ["ProfileSaved"] = "Profile \"{0}\" saved ({1} rules)",
        ["ProfileApplied"] = "Profile \"{0}\" applied",
        ["ProfileDeleteTitle"] = "Delete profile",
        ["ProfileDeleteMessage"] = "Delete profile \"{0}\"? Active rules are not changed.",
        ["ProfileDeleted"] = "Profile \"{0}\" deleted",
        ["StartupFailed"] = "Windows did not allow changing start-up (check Settings › Apps › Startup)",
        ["SettingsSaveFailed"] = "Settings could not be saved",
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
        ["VersionLabel"] = "Version {0}",
        ["UpdateAvailable"] = "New version {0} available",
        ["UpToDate"] = "You have the latest version ({0})",
        ["Downloading"] = "Downloading version {0}…",
        ["Installing"] = "Installing version {0}. AudioLanes will restart.",
        ["UpdateRolledBack"] = "Version {0} did not start correctly and the previous version was restored",
        ["UpdateNetwork"] = "Could not reach the update server",
        ["UpdateTampered"] = "The update failed the security check and was discarded",
        ["UpdateNotConfigured"] = "Updates are not configured in this build",
        ["UpdateInstallFailed"] = "The update could not be installed",
        ["UpdateInstallLocation"] = "Cannot update from this folder. Reinstall AudioLanes with its installer",
        ["UpdateElevationCancelled"] = "Update cancelled: administrator permission is required",
    };

    private readonly Dictionary<string, string> _table;
    private readonly CultureInfo _culture;

    public Strings(CultureInfo culture)
    {
        _culture = culture ?? throw new ArgumentNullException(nameof(culture));
        _table = culture.TwoLetterISOLanguageName == "es" ? Es : En;
    }

    public static Strings Current => new(CultureInfo.CurrentUICulture);

    /// <summary>Shows a message in the status bar from outside the view model (e.g. hotkey registration).</summary>
    public string Get(string key) => this[key];

    public string this[string key] => _table.TryGetValue(key, out var value) ? value : key;

    public string Format(string key, params object[] args) => string.Format(_culture, this[key], args);

    internal static IEnumerable<string> MissingTranslations() =>
        Es.Keys.Except(En.Keys).Concat(En.Keys.Except(Es.Keys));
}
