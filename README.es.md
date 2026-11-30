<p align="center"><img src="docs/logo.png" width="112" alt="Logo de AudioLanes"></p>

<h1 align="center">AudioLanes</h1>
<p align="center">Elige por dónde suena cada aplicación de Windows: el navegador por los auriculares y la música por los altavoces, a la vez.</p>
<p align="center"><a href="README.md">English</a></p>

---

## Funciones
- **Una salida por aplicación**: auriculares, altavoces, HDMI… cada app suena donde elijas, simultáneamente.
- **Recordar**: fija una app a un dispositivo y AudioLanes lo reaplica cada vez que la app vuelve a sonar.
- **Micrófono por aplicación**: Discord con el micro del headset y OBS con otro.
- **Perfiles** (Gaming, Trabajo…) que se aplican con un clic o con Ctrl+Alt+1…9.
- **Vive en la bandeja del sistema** y puede **iniciarse con Windows**; las reglas se reaplican al reiniciar una app o reconectar un dispositivo.
- **Medidores de nivel en directo** y **volumen y silencio por aplicación**.
- **Actualización con un clic**: firmada, verificada, instalada y reiniciada automáticamente, y con vuelta atrás sola si una versión nueva no arranca.
- **Interfaz WinUI 3 minimalista y responsive**: Mica, tema claro/oscuro/alto contraste, teclado y Narrador, español/inglés.
- **Segura por diseño**: sin permisos de administrador, sin telemetría, red solo para actualizaciones firmadas, configuración validada con copia de seguridad automática.

## Requisitos
Windows 10 1803 o posterior / Windows 11 (x64).

## Instalación
**Microsoft Store** (recomendado, próximamente): firmada por Microsoft y con actualizaciones automáticas.

**Instalador:** Descarga **`AudioLanes-Setup-vX.Y.Z.exe`** desde [Releases](https://github.com/z115666/AudioLanes-releases/releases/latest), haz doble clic y acepta el aviso de Control de cuentas (UAC). Se instala en *Archivos de programa*, aparece en el menú Inicio y se desinstala desde *Configuración › Aplicaciones*. SmartScreen puede avisar porque el instalador no está firmado: *Más información › Ejecutar de todas formas*.

## Uso
1. Ejecuta `AudioLanes.exe`.
2. Pon a sonar tus aplicaciones: aparecerán en la lista.
3. Elige la salida en el selector de cada una. Pulsa la chincheta para recordarla.
4. Cuando salga una versión nueva, un aviso te ofrecerá **Actualizar y reiniciar**.

## Compilar
- Visual Studio 2022 (17.8+) con las cargas **Desarrollo de escritorio de .NET** y **Desarrollo de aplicaciones WinUI**, o
- SDK de .NET 8 en Windows:
  ```powershell
  dotnet test tests/AudioLanes.Core.Tests
  dotnet publish src/AudioLanes.App -c Release -r win-x64 -p:Platform=x64 -o publish
  ```

## Estructura
| Proyecto | Función |
|----------|---------|
| `AudioLanes.Core` | Dominio, motor de enrutado, persistencia de reglas, validación (multiplataforma) |
| `AudioLanes.Presentation` | ViewModels independientes de la UI y con tests |
| `AudioLanes.Windows` | Interop con Core Audio y enrutado por aplicación |
| `AudioLanes.Updater` | Instalador con reversión automática (NativeAOT) |
| `AudioLanes.App` | Aplicación de escritorio WinUI 3 |
| `tests/AudioLanes.Core.Tests` | Tests xUnit |

Documentación de ingeniería: [requisitos](docs/REQUIREMENTS.md) · [arquitectura](docs/ARCHITECTURE.md) · [modelo de amenazas](docs/THREAT_MODEL.md) · [SDLC](docs/SDLC.md) · [pruebas](docs/TESTING.md).

## Cómo funciona
AudioLanes usa el mismo mecanismo que *Configuración › Sonido › Volumen de aplicaciones y preferencias de dispositivo* (ver [ADR-0002](docs/adr/0002-undocumented-audio-policy-api.md)). Algunas apps solo cambian de salida en la siguiente reproducción o tras reiniciarse.

## Licencia
[MIT](LICENSE) © 2026 Alberto.
