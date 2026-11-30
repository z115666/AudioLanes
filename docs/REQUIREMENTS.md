# Requisitos — AudioLanes 0.1

## Problema
Con varias aplicaciones sonando a la vez, Windows envía todo a la salida predeterminada. Caso real: el navegador debe sonar por los **auriculares** mientras Nightcore Studio suena por los **altavoces**, a la vez, sin tocar la configuración del sistema cada vez.

## Requisitos funcionales
| ID | Requisito | Criterio de aceptación |
|----|-----------|------------------------|
| RF-01 | Listar las aplicaciones que tienen sesión de audio | Aparecen en ≤ 2 s desde que empiezan a sonar; desaparecen al cerrar |
| RF-02 | Elegir la salida de cada aplicación | Al cambiar el selector, el audio pasa al dispositivo elegido sin reiniciar la app (salvo apps que no soportan cambio en caliente, ver RNF-07) |
| RF-03 | Convivencia | Varias apps suenan simultáneamente por salidas distintas |
| RF-04 | Volver a la salida predeterminada | Opción "Predeterminado del sistema" en cada selector |
| RF-05 | Recordar la salida por aplicación | Con "Recordar" activo, la elección se reaplica cuando la app vuelve a sonar o se reinicia |
| RF-06 | Volumen y silencio por aplicación | Deslizador 0–100 y botón de silencio que actúan sobre todas las sesiones de la app |
| RF-07 | Buscar aplicaciones | Filtro por nombre visible o ejecutable |
| RF-08 | Restablecer todo | Con confirmación; todas las apps a predeterminado y reglas borradas |
| RF-09 | Dispositivo desconectado | La app pasa a mostrar "Predeterminado"; la regla se conserva y se reaplica al reconectar |
| RF-10 | Actualización con un clic | Al arrancar se comprueba si hay versión nueva; "Actualizar y reiniciar" descarga, verifica, instala y reabre la app sin más pasos |
| RF-12 | Micrófono por aplicación | Cada app que graba muestra un selector de micrófono; la elección se puede recordar |
| RF-13 | Bandeja del sistema e inicio con Windows | Cerrar la ventana mantiene la app en la bandeja; opción de iniciar minimizada con la sesión |
| RF-14 | Perfiles | Guardar la configuración con nombre y aplicarla con un clic o Ctrl+Alt+1…9 |
| RF-15 | Medidores de nivel | Nivel en directo por app con la ventana visible |
| RF-16 | Reconexión | Al reconectar un dispositivo, las apps con regla vuelven a él solas |
| RF-11 | Reversión automática | Si la versión nueva no arranca correctamente, se restaura la anterior y se informa al usuario |

## Requisitos no funcionales
| ID | Requisito |
|----|-----------|
| RNF-01 | Windows 10 1803+ / Windows 11, x64 (ARM64 compilable) |
| RNF-02 | Sin privilegios de administrador (`asInvoker`) |
| RNF-03 | Red mínima: solo HTTPS a GitHub para buscar y descargar actualizaciones firmadas (ADR-0005). Sin telemetría ni datos del usuario en las peticiones |
| RNF-04 | Interfaz minimalista y *responsive*: diseño en una línea ≥ 640 px y apilado por debajo |
| RNF-05 | Accesible: navegable con teclado, nombres de automatización en todos los controles, compatible con alto contraste y tema claro/oscuro |
| RNF-06 | Bilingüe es/en según el idioma de Windows |
| RNF-07 | Degradación controlada: si la API de enrutado no existe, la app lo detecta, avisa y sigue permitiendo volumen/silencio |
| RNF-08 | Persistencia robusta: escritura atómica, copia `.bak` y validación de todo lo leído |
| RNF-09 | Una sola instancia |

## Fuera de alcance (0.1)
Icono en la bandeja del sistema, inicio con Windows, enrutado de micrófonos, versión macOS (ver ADR-0001), firma Authenticode.
