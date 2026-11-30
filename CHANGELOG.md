# Changelog

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/); versiones [SemVer](https://semver.org/lang/es/).

## [0.3.0] - 2026-11-30
### Añadido
- Micrófono por aplicación: elige qué micrófono usa cada app (por ejemplo, Discord con el del headset y OBS con otro), con su propia regla recordada.
- Icono en la bandeja del sistema: al cerrar la ventana AudioLanes sigue funcionando y aplicando tus reglas. Menú con perfiles y Salir.
- Iniciar con Windows (minimizado en la bandeja), activable desde el menú ⋯.
- Perfiles: guarda la configuración actual con un nombre (Gaming, Trabajo…) y aplícala con un clic o con Ctrl+Alt+1…9.
- Medidores de nivel en directo por aplicación (solo con la ventana visible).
- Al volver a conectar un dispositivo, las apps con regla vuelven a él automáticamente.

## [0.2.0] - 2026-11-30
### Cambiado
- Licencia MIT (antes: todos los derechos reservados).
### Añadido
- Paquete para la Microsoft Store (MSIX) generado por el CI; en esa versión las actualizaciones las gestiona la Store.

## [0.1.5] - 2026-11-24
### Corregido
- La actualización automática volvía a la versión anterior aunque la nueva arrancaba bien: la app leía mal su propio número de versión (el identificador de compilación era demasiado largo) y se identificaba como 0.0.0.
- El instalador de actualizaciones usa un nombre de archivo único en cada ejecución, para no chocar con uno anterior que siga abierto o lo esté analizando el antivirus.

## [0.1.4] - 2026-11-24
### Mejorado
- Registro paso a paso de las actualizaciones en `%LOCALAPPDATA%\AudioLanes\logs\update.log`.
- El instalador espera más a que la versión nueva arranque, para dar tiempo a los análisis del antivirus.
- Las notas de la versión se muestran como texto limpio en la app.

## [0.1.3] - 2026-11-23
### Añadido
- Instalador `AudioLanes-Setup.exe`: doble clic, permiso de administrador (UAC) y se instala en Archivos de programa con acceso en el menú Inicio; se desinstala desde Configuración › Aplicaciones.
### Corregido
- La app decía que Windows no permitía elegir la salida por aplicación en equipos que sí lo permiten (comprobación de arranque demasiado estricta).
- Registro de diagnóstico en `%LOCALAPPDATA%\AudioLanes\logs\diagnostics.log` (versión de Windows y estado de la API, sin datos personales).

### Añadido (cont.)
- Las actualizaciones automáticas piden permiso de administrador cuando la app está en Archivos de programa, y la reabren con tus permisos normales.

## [0.1.2] - 2026-11-23
Primera versión publicada de AudioLanes.
- Elige por qué salida suena cada aplicación (auriculares, altavoces, HDMI…), con varias sonando a la vez.
- Volumen y silencio por aplicación, y opción de recordar la salida de cada una.
- Actualización con un clic, firmada y verificada, con vuelta automática a la versión anterior si algo falla.

## [0.1.0] - 2026-11-23
### Añadido
- Selector de salida de audio por aplicación (auriculares, altavoces, HDMI...) con varias apps sonando a la vez por salidas distintas.
- Volumen y silencio por aplicación.
- "Recordar" salida por aplicación, reaplicada automáticamente al reiniciar la app.
- Búsqueda, restablecer todo con confirmación, acceso a la configuración de sonido de Windows.
- Interfaz WinUI 3 minimalista y responsive (Mica, tema claro/oscuro, alto contraste, teclado, Narrador), en español e inglés.
- Persistencia atómica con copia `.bak` y validación estricta.
- Actualización con un clic: aviso de nueva versión al arrancar, descarga verificada (firma ECDSA + SHA-256), instalación y reinicio automáticos, con vuelta automática a la versión anterior si la nueva no arranca.
- CI: tests, formato, paquetes vulnerables, secretos, empaquetado con SHA-256, manifiesto firmado y *releases* por tag.
