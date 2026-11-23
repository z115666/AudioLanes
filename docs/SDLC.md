# Ciclo de vida de desarrollo seguro

| Fase | Entregables en este repositorio |
|------|----------------------------------|
| 1. Requisitos | [REQUIREMENTS.md](REQUIREMENTS.md): funcionales y no funcionales (seguridad, accesibilidad, rendimiento) con criterios de aceptación |
| 2. Diseño | [ARCHITECTURE.md](ARCHITECTURE.md) + ADRs, [THREAT_MODEL.md](THREAT_MODEL.md) (STRIDE) |
| 3. Implementación | Analizadores .NET estrictos y avisos como errores, `Nullable` activado, `.editorconfig`, validación por lista blanca, mínimo privilegio, sin dependencias de terceros en runtime |
| 4. Verificación | [TESTING.md](TESTING.md): tests unitarios, formato, vulnerables, secretos (CI) y pruebas manuales |
| 5. Publicación | Tag `vX.Y.Z` → CI compila, prueba, empaqueta ZIP + SHA-256 y crea la *release* |
| 6. Mantenimiento | Dependabot semanal, `SECURITY.md`, CHANGELOG, revisión del modelo de amenazas en cada PR (plantilla) |

## Versionado y reversión
- SemVer. Cada versión publicada queda como *tag* y *release* con su ZIP y hash: volver atrás es descargar la *release* anterior y sustituir la carpeta.
- `rules.json` lleva `schemaVersion`. Una versión nunca borra campos que entienda una anterior; si cambia el esquema se sube la versión y se documenta la migración en el CHANGELOG.
- Cada guardado conserva la configuración previa en `rules.json.bak`.
- Para deshacer los cambios de audio en Windows: menú ⋯ › Restablecer todo, o Configuración › Sonido › Volumen de aplicaciones › Restablecer.

## Primer arranque del repositorio (una vez)
1. `dotnet restore AudioLanes.sln` en Windows genera los `packages.lock.json`; súbelos al repo. A partir de ahí el CI restaura en modo bloqueado.
2. Activa en GitHub la protección de `main`: PR obligatoria y CI en verde.

## Pendiente conocido
- El proyecto WinUI (`AudioLanes.App`) compila con avisos como información, no como error (el código XAML generado no se puede verificar fuera de Windows). Endurecer cuando el CI esté estable.
