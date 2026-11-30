# Plan de pruebas

## Automáticas (CI, cada push/PR)
- 121 pruebas unitarias xUnit: validación, persistencia (atómica, `.bak`, JSON malicioso), resolución de dispositivos, agrupado, motor de enrutado (reglas, reinicio con PID nuevo, dispositivo desconectado, sistema no compatible) y ViewModels (sin eco al SO, periodo de gracia del volumen, filtro, confirmación de restablecer, paridad de traducciones) y actualizaciones (firma válida/manipulada/de otra clave, *downgrade*, host no permitido y redirecciones, hash, tamaño, *zip slip*, *zip bomb*, instalación, reversión por fallo o bloqueo, argumentos del instalador, carpeta de instalación no válida).
- Compilación con analizadores .NET (`latest-recommended`) y avisos como errores en Core, Presentation y Windows.
- `dotnet format --verify-no-changes`, auditoría de paquetes vulnerables y búsqueda de secretos (gitleaks).

## Manual (antes de cada versión y tras cada actualización grande de Windows)
| # | Prueba | Esperado |
|---|--------|----------|
| M1 | Abrir YouTube en el navegador y Nightcore Studio reproduciendo | Ambas aparecen en ≤ 2 s con punto verde |
| M2 | Navegador → Auriculares, Nightcore Studio → Altavoces | Suenan a la vez cada una por su salida |
| M3 | Activar "Recordar" en Nightcore Studio, cerrarla y volver a abrirla | Vuelve a los altavoces sola; la barra de estado indica "Regla aplicada" |
| M4 | Desconectar los auriculares con el navegador asignado | El selector muestra "Predeterminado"; al reconectar vuelve a auriculares si tenía regla |
| M5 | Mover volumen y silencio | Afecta solo a esa app; el deslizador no "salta" mientras se arrastra |
| M6 | Redimensionar de 1000 px a 360 px de ancho | Tarjetas en una línea ↔ apiladas, sin cortes ni solapes |
| M7 | Solo teclado (Tab, flechas, Espacio, F5) | Todo accesible y con foco visible |
| M8 | Narrador | Cada control anuncia su función con el nombre de la app ("Salida de audio de Google Chrome") |
| M9 | Tema claro, oscuro y alto contraste | Legible en los tres |
| M10 | Idioma de Windows en inglés | Interfaz y mensajes en inglés |
| M11 | Restablecer todo → Cancelar / Restablecer | Cancelar no cambia nada; Restablecer devuelve todo a predeterminado |
| M12 | Abrir la app dos veces | Se trae al frente la ventana existente |
| M13 | Editar `rules.json` con basura y reiniciar | Arranca, usa `.bak` o ninguna regla, sin errores |
| M14 | Instalar vX, publicar vX+1, abrir la app | En ≤ 10 s aparece "Nueva versión"; "Actualizar y reiniciar" la instala y reabre la app con la versión nueva |
| M15 | Publicar una versión que falla al arrancar (rama de pruebas) | Se restaura la anterior y aparece el aviso de reversión |
| M16 | Sin conexión, "Buscar actualizaciones" | Mensaje de error de red; la app sigue funcionando |
| M17 | Instalar con `AudioLanes-Setup.exe` | UAC, instalación en Archivos de programa, acceso en Inicio, app abierta sin elevación |
| M18 | Actualizar desde Archivos de programa y cancelar el UAC | Aviso "hace falta aceptar el permiso"; la app sigue abierta y sin cambios |
| M19 | Desinstalar desde Configuración › Aplicaciones | Desaparecen la carpeta, `.previous` y el acceso de Inicio |
| M20 | Discord en llamada: elegir otro micrófono | Los demás oyen el micrófono elegido; con «Recordar», se mantiene al reiniciar Discord |
| M21 | Cerrar la ventana | Sigue el icono en la bandeja; clic lo reabre; «Salir» cierra de verdad |
| M22 | «Iniciar con Windows» y reiniciar sesión | AudioLanes arranca oculto en la bandeja |
| M23 | Guardar dos perfiles y pulsar Ctrl+Alt+1 / Ctrl+Alt+2 | Se aplica cada perfil y lo indica la barra de estado |
| M24 | Desconectar y reconectar los auriculares con una regla | Al reconectar, la app vuelve a los auriculares sola |
| M25 | Medidores con música sonando | La barra de la app se mueve; al ocultar la ventana no consume CPU |
