# Security Policy / Política de seguridad

Please report vulnerabilities privately through GitHub **Security → Report a vulnerability** (private vulnerability reporting). Do not open public issues for security problems.

Comunica las vulnerabilidades de forma privada desde GitHub **Security → Report a vulnerability**. No abras issues públicas para problemas de seguridad.

## Supported versions
Only the latest release receives fixes. / Solo la última versión recibe correcciones.

## Security properties
- Runs without administrator rights (`asInvoker`); updates ask for UAC only when installed in Program Files. / Sin privilegios de administrador; las actualizaciones piden UAC solo si está en Archivos de programa.
- No telemetry. Network is only used for HTTPS update checks against GitHub; updates are ECDSA-signed and SHA-256 verified. Microsoft Store builds are updated by the Store. / Sin telemetría. Red solo para actualizaciones firmadas (ECDSA + SHA-256); la versión de la Store la actualiza la Store.
- Settings stored only in `%LOCALAPPDATA%\AudioLanes\`. / Configuración solo en `%LOCALAPPDATA%\AudioLanes\`.

See / Ver [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md).
