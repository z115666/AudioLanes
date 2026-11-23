# ADR-0005 · Actualización automática firmada con reversión

**Estado:** aceptada · 2026-11-23

## Contexto
Se quiere actualizar con un clic, como las apps modernas. El código está en un repositorio **privado**: la app no puede consultar sus *releases* sin llevar un token, y un token dentro del `.exe` sería extraíble por cualquiera.

## Decisión
1. **Canal público solo de binarios**: `z115666/AudioLanes-releases` (sin código). La app lee `releases/latest/download/latest.json`.
2. **Autenticidad independiente del alojamiento**: el CI firma `latest.json` con **ECDSA P-256 / SHA-256**. La clave privada solo existe como secreto `UPDATE_SIGNING_KEY` de GitHub Actions; la pública va compilada en la app (`update-public-key.pem`). Comprometer el repo de *releases* no permite publicar una actualización aceptada.
3. **Verificaciones en la app, en este orden**: host permitido (también tras redirecciones) → tamaño máximo → firma → esquema del manifiesto → versión estrictamente mayor (anti-downgrade/replay) → host del paquete → tamaño declarado → SHA-256 → extracción segura (sin *zip slip*, límite de tamaño y número de entradas) → presencia de `AudioLanes.exe` y del instalador.
4. **Instalador externo** (`AudioLanes.Updater.exe`, NativeAOT, sin dependencias): espera a que la app se cierre, mueve la versión actual a `<carpeta>.previous`, coloca la nueva, la arranca y espera su **marca de salud** (`health.txt` con la versión). Si no llega en 45 s o el proceso muere, **revierte automáticamente** y la app avisa al arrancar.
5. **Fallo cerrado**: sin clave configurada, el botón de actualizar está desactivado y no se hace ninguna petición.

## Consecuencias
- La app pasa a hacer peticiones HTTPS a `github.com` (y a sus CDN de descargas): una al arrancar y las que pida el usuario. Se actualizan RNF-03 y el modelo de amenazas.
- Instalación con `AudioLanes-Setup.exe` (Inno Setup) en `Program Files`. Si la carpeta no es escribible por el usuario, el instalador de actualizaciones se lanza con UAC (`runas`) y reabre la app **sin elevación** (a través de Explorer). Si el usuario cancela el UAC, no se cierra la app ni se toca nada.
- Rotar la clave rompe la cadena de confianza de las versiones ya instaladas: solo se rota si se compromete (requiere reinstalar manualmente una vez).
- Sin firma Authenticode, SmartScreen puede avisar al arrancar versiones nuevas. Firma de código: mejora futura.
