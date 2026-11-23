# Security Policy / Política de seguridad

This is a private project. Report vulnerabilities privately to the repository owner (GitHub private vulnerability reporting or direct message). Do not open public issues for security problems.

Proyecto privado. Comunica cualquier vulnerabilidad de forma privada al propietario del repositorio. No abras issues públicas para problemas de seguridad.

## Supported versions
Only the latest release receives fixes. / Solo la última versión recibe correcciones.

## Security properties
- Runs without administrator rights (`asInvoker`). / Sin privilegios de administrador.
- No telemetry. Network is only used for HTTPS update checks against GitHub; updates are ECDSA-signed and SHA-256 verified. / Sin telemetría. Red solo para buscar actualizaciones en GitHub por HTTPS; firmadas con ECDSA y verificadas con SHA-256.
- Settings stored only in `%LOCALAPPDATA%\AudioLanes\`. / Configuración solo en `%LOCALAPPDATA%\AudioLanes\`.

See / Ver [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md).
