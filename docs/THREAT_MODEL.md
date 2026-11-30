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
| TB4 | Internet → app | `latest.json`, su firma y el paquete `.zip` de actualización |
| TB5 | App → instalador | Argumentos de línea de comandos y carpeta `staged` |

La única salida de red es HTTPS a `github.com` y sus CDN de descargas, para actualizaciones (ADR-0005).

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
| S/T | Actualización maliciosa (repo de *releases* comprometido, MITM, DNS) | Firma ECDSA P-256 del manifiesto con clave pública compilada; SHA-256 del paquete dentro del manifiesto firmado; solo HTTPS y hosts permitidos, revalidados tras redirecciones | Mitigado · tests |
| T | *Downgrade*/repetición de un manifiesto antiguo firmado | Solo se acepta una versión estrictamente mayor que la instalada | Mitigado · tests |
| T | *Zip slip* o *zip bomb* en el paquete | Rutas relativas validadas dentro del destino, sin `..`, `:` ni absolutas; límites de tamaño real/declarado y de número de entradas | Mitigado · tests |
| E | Abuso del instalador con argumentos manipulados | Rutas absolutas obligatorias, `source` dentro de `work`, `target` sin solapar y con `AudioLanes.exe`; lanzado sin *shell* (`ArgumentList`) | Mitigado · tests |
| D | Versión nueva que no arranca deja la app inutilizable | Marca de salud con versión y reversión automática a `.previous`; la anterior se conserva | Mitigado · tests |
| I | Robo de la clave de firma | Solo en secretos de GitHub; el script la envía por *stdin* sin tocar disco; guarda en CI que compara con la pública del repo | Mitigado |
| E | El instalador elevado arranca la app con privilegios de administrador | El instalador relanza la app con el token normal del usuario (Explorer); Inno Setup usa `runasoriginaluser` | Mitigado |
| E | *Malware* con los permisos del usuario modifica el instalador o el paquete en `%LOCALAPPDATA%` antes del UAC | Requiere que el equipo ya esté comprometido con la misma cuenta; el aviso de UAC muestra un ejecutable sin firma. Riesgo residual documentado; mitigación futura: firma Authenticode y verificación de firma en el instalador | Aceptado |
| T | `profiles.json` / `settings.json` manipulados | Mismas garantías que `rules.json`: tamaño máximo, profundidad, validación por campo, escritura atómica y `.bak` | Mitigado · tests |
| E | Persistencia de inicio abusada (clave `Run`) | Solo HKCU, solo si el usuario lo activa; el valor es la ruta del propio ejecutable entre comillas + `--minimized`, nunca texto del usuario; en la Store se usa `StartupTask` | Mitigado |
| D | Atajos globales en conflicto con otras apps | `RegisterHotKey` falla sin efectos si otra app ya los usa y se avisa en la barra de estado | Mitigado |
| E | Dependencia comprometida | Sin dependencias de terceros en runtime (ADR-0004), Dependabot, auditoría de vulnerables en CI, *lock files* | Mitigado |

## Riesgos residuales
- Acciones de GitHub referenciadas por versión mayor (no por SHA). Dependabot las agrupa y actualiza; fijar a SHA antes de distribuir binarios fuera del uso personal.
- Las versiones mayores de dependencias no se proponen automáticamente: se revisan a mano.
- Binario sin firma Authenticode: SmartScreen puede avisar al arrancar versiones nuevas.
- Si se roba `UPDATE_SIGNING_KEY` y el token de publicación, se podría distribuir una actualización maliciosa: proteger la cuenta de GitHub con 2FA/passkey y usar un token *fine-grained* limitado al repo de *releases*.
