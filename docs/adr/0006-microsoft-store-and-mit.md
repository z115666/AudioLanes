# ADR-0006 · Distribución en la Microsoft Store y licencia MIT

**Estado:** aceptada · 2026-11-30

## Contexto
Los ejecutables sin firma Authenticode provocan avisos de SmartScreen y análisis de antivirus (AVG CyberCapture). La firma gratuita de SignPath Foundation exige repo público y figura «SignPath Foundation» como editor. La Microsoft Store ofrece registro gratuito para particulares y firma, alojamiento y actualización de los paquetes MSIX.

## Decisión
- Licencia **MIT** y repositorio público (portfolio, transparencia del modelo de seguridad).
- Canal principal: **Microsoft Store**, gratis. Compilación `-p:StoreBuild=true` → paquete MSIX (`.msixupload`) generado por el CI en cada release; la identidad del paquete se toma de variables del repositorio (`STORE_IDENTITY_NAME`, `STORE_PUBLISHER`, `STORE_PUBLISHER_DISPLAY_NAME`) reservadas en Partner Center.
- En la versión Store el actualizador propio queda **desactivado en compilación** (`STORE_BUILD`): actualiza la Store.
- Se mantiene el canal GitHub (instalador + actualización firmada) como alternativa.
- No se solicita SignPath.

## Riesgos
- La app usa una API de Windows no documentada (ADR-0002); la certificación de la Store podría objetarla. EarTrumpet, que usa la misma, está publicado en la Store.
