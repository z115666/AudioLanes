# Ciclo de vida de desarrollo seguro

| Fase | Entregables en este repositorio |
|------|----------------------------------|
| 1. Requisitos | [REQUIREMENTS.md](REQUIREMENTS.md): funcionales y no funcionales (seguridad, accesibilidad, rendimiento) con criterios de aceptación |
| 2. Diseño | [ARCHITECTURE.md](ARCHITECTURE.md) + ADRs, [THREAT_MODEL.md](THREAT_MODEL.md) (STRIDE) |
| 3. Implementación | Analizadores .NET estrictos y avisos como errores, `Nullable` activado, `.editorconfig`, validación por lista blanca, mínimo privilegio, sin dependencias de terceros en runtime |
| 4. Verificación | [TESTING.md](TESTING.md): tests unitarios, formato, vulnerables, secretos (CI) y pruebas manuales |
| 5. Publicación | Tag `vX.Y.Z` → CI compila, prueba, empaqueta ZIP + SHA-256, firma `latest.json` y publica la *release* en el repo privado y en el canal público de actualizaciones |
| 6. Mantenimiento | Dependabot semanal, `SECURITY.md`, CHANGELOG, revisión del modelo de amenazas en cada PR (plantilla) |

## Cómo publicar una versión
1. Sube `<Version>` en `Directory.Build.props` y añade la sección `## [X.Y.Z]` al CHANGELOG (es la nota que verá el usuario en la app).
2. `git commit`, `git tag vX.Y.Z`, `git push --follow-tags`.
3. El CI hace el resto. Las apps instaladas lo detectan al arrancar.

## Versionado y reversión
- SemVer. Cada versión publicada queda como *tag* y *release* con su ZIP y hash: volver atrás es descargar la *release* anterior y sustituir la carpeta.
- `rules.json` lleva `schemaVersion`. Una versión nunca borra campos que entienda una anterior; si cambia el esquema se sube la versión y se documenta la migración en el CHANGELOG.
- Cada guardado conserva la configuración previa en `rules.json.bak`.
- La actualización automática conserva la versión anterior en `<carpeta>.previous` y revierte sola si la nueva no arranca. Reversión manual: cerrar la app, renombrar la carpeta actual y quitar `.previous` a la anterior.
- Para deshacer los cambios de audio en Windows: menú ⋯ › Restablecer todo, o Configuración › Sonido › Volumen de aplicaciones › Restablecer.

## Primer arranque del repositorio (una vez)
1. `dotnet restore AudioLanes.sln` en Windows genera los `packages.lock.json`; súbelos al repo. En cuanto existen, el CI restaura con `--locked-mode` (falla si alguien cambia una dependencia sin actualizar el lock).
2. Activa en GitHub la protección de `main`: PR obligatoria y CI en verde.
3. Canal de actualizaciones (ADR-0005):
   - Crea el repo **público** vacío `z115666/AudioLanes-releases` (solo contendrá *releases*).
   - Crea un token *fine-grained* con acceso **solo** a ese repo y permiso *Contents: Read and write*; guárdalo como secreto `RELEASES_TOKEN` del repo privado.
   - Ejecuta `scripts/New-UpdateSigningKey.ps1` (PowerShell 7) y haz commit de `update-public-key.pem`.

## Pendiente conocido
- El proyecto WinUI (`AudioLanes.App`) compila con avisos como información, no como error (el código XAML generado no se puede verificar fuera de Windows). Endurecer cuando el CI esté estable.
