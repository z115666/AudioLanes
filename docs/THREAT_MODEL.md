# Modelo de amenazas (STRIDE) — AudioLanes 0.1

## Activos
- Configuración de audio por aplicación del usuario (integridad / disponibilidad).
- `rules.json` en `%LOCALAPPDATA%\AudioLanes\` (integridad).
- Equipo del usuario (la app no debe convertirse en vector de escalada).

## Fronteras de confianza
| # | Frontera | Datos que la cruzan |
|---|----------|---------------------|
| TB1 | Sistema operativo → app | Ids y nombres de dispositivos, PIDs, nombres/descripciones de procesos, nombres de sesión |
| TB2 | Disco → app | `rules.json` / `rules.json.bak` (cualquier proceso del usuario puede modificarlos) |
| TB3 | Usuario → app | Texto de búsqueda, selección de dispositivo, volumen |

La app **no** tiene frontera de red: no abre sockets ni hace peticiones.

## Amenazas y controles
| STRIDE | Amenaza | Control | Estado |
|--------|---------|---------|--------|
| S | Un proceso malicioso se nombra como otro (`chrome.exe`) para heredar su regla | Impacto limitado a elegir por qué altavoz suena ese proceso. Aceptado y documentado | Aceptado |
| T | Manipulación de `rules.json` (ids/nombres arbitrarios, rutas, caracteres de control, JSON enorme o profundo) | Límite 256 KB, `MaxDepth=8`, máx. 500 reglas, lista blanca por campo (regex con *timeout*), entradas inválidas descartadas | Mitigado · tests |
| T | Escritura interrumpida corrompe la configuración | Escritura atómica (temp + `File.Replace`) y `.bak`; si el principal es ilegible se usa la copia | Mitigado · tests |
| R | Sin registro de cambios | No aplica (app personal sin multiusuario); `crash.log` sin datos personales | Aceptado |
| I | Fuga de información en logs | Solo tipo, mensaje y traza de excepciones; sin nombres de apps ni dispositivos | Mitigado |
| D | Cadenas del SO enormes o con caracteres de control bloquean la UI | `TextSanitizer`: recorte a 256, eliminación de controles | Mitigado |
| D | Regex catastrófica (ReDoS) | Regex generadas, ancladas, sin retroceso anidado y con `matchTimeout` 250 ms | Mitigado |
| D | API no documentada cambia y provoca fallo | Detección de capacidad al arrancar, degradación controlada (ADR-0002) | Mitigado |
| D | Llamada COM bloqueante congela la UI | Todas las llamadas fuera del hilo de UI; reentrada evitada en refresco y comandos | Mitigado |
| E | La app pide elevación o lanza comandos | Manifiesto `asInvoker`; el único lanzamiento es la URI fija `ms-settings:apps-volume` | Mitigado |
| E | Dependencia comprometida | Sin dependencias de terceros en runtime (ADR-0004), Dependabot, auditoría de vulnerables en CI, *lock files* | Mitigado |

## Riesgos residuales
- Acciones de GitHub referenciadas por versión mayor (no por SHA). Dependabot las actualiza; fijar a SHA antes de distribuir binarios fuera del uso personal.
- Binario sin firma de código: SmartScreen avisará en el primer arranque.
