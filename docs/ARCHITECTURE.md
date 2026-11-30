# Arquitectura

```
┌──────────────────────── AudioLanes.App (WinUI 3) ───────────────────────┐
│ MainWindow · AppRowControl · DialogPrompts · CrashLog · composition root │
└───────────────┬─────────────────────────────────────────────────────────┘
                │ x:Bind (MVVM)
┌───────────────▼──────────── AudioLanes.Presentation (net8.0) ───────────┐
│ MainViewModel · AppSessionViewModel · DeviceOption · Strings (es/en)     │
└───────────────┬─────────────────────────────────────────────────────────┘
                │
┌───────────────▼──────────────── AudioLanes.Core (net8.0) ───────────────┐
│ RoutingEngine · RuleBook · AppGrouper · DeviceResolver · InputValidator  │
│ JsonRuleStore · interfaces IAudioDevice/Session/RoutingService           │
└───────────────▲─────────────────────────────────────────────────────────┘
                │ implementa
┌───────────────┴──────────── AudioLanes.Windows (net8.0-windows) ────────┐
│ Core Audio (IMMDeviceEnumerator, IAudioSessionManager2, ...)             │
│ AudioPolicyConfig (API no documentada, aislada; ADR-0002)                │
└─────────────────────────────────────────────────────────────────────────┘

┌──────────── AudioLanes.Updater (NativeAOT, proceso aparte) ─────────────┐
│ Sustituye la carpeta de la app, comprueba que arranca, revierte si falla │
└─────────────────────────────────────────────────────────────────────────┘
```

## Flujo de actualización (ADR-0005)
```
App ──HTTPS──► latest.json + .sig ──► firma ECDSA ✔ ──► versión > actual ✔
    ──HTTPS──► paquete .zip ──► SHA-256 ✔ ──► extracción segura ──► staged/
    ──lanza──► Updater ──(app se cierra)──► carpeta → .previous, staged → carpeta
                         └► arranca nueva ──► health.txt ✔ → fin
                                           └► ✘ → restaura .previous + aviso
```

## Principios de UI aplicados
- **MVVM estricto**: las vistas no contienen lógica; los ViewModels no conocen WinUI y se prueban con tests unitarios.
- **Bindings compilados (`x:Bind`)** con funciones puras para texto/glifos: errores de binding en compilación, no en ejecución.
- **Diseño responsive por componente**: cada tarjeta (`AppRowControl`) decide su diseño por su propio ancho (`VisualStateManager`), no por el de la ventana.
- **Tokens de diseño** centralizados en `App.xaml` (espaciados, radios, tamaños) y recursos de tema del sistema (Mica, claro/oscuro, alto contraste).
- **Estados explícitos**: vacío, ocupado (selector deshabilitado durante el cambio), aviso de capacidad (InfoBar), barra de estado con `LiveSetting=Polite` para lectores de pantalla.
- **Sin bloqueo del hilo de UI**: toda llamada de audio va a un hilo MTA del *thread pool*.
- **Acciones destructivas** con confirmación y botón por defecto = Cancelar.

## Flujo de un ciclo (cada 1,5 s)
1. `MainViewModel.RefreshAsync` → `Task.Run(engine.Refresh)`.
2. `RoutingEngine` lee dispositivos y sesiones, aplica reglas recordadas a PIDs nuevos y agrupa por ejecutable.
3. El ViewModel reconcilia filas sin recrearlas (sin parpadeos, se conserva el foco) y sin devolver cambios al sistema.

## Decisiones (ADR)
- [ADR-0001](adr/0001-windows-first-winui3.md) Windows primero con C#/WinUI 3
- [ADR-0002](adr/0002-undocumented-audio-policy-api.md) API de política de audio no documentada
- [ADR-0003](adr/0003-polling-instead-of-com-callbacks.md) Sondeo en lugar de callbacks COM
- [ADR-0004](adr/0004-no-third-party-runtime-dependencies.md) Sin dependencias de terceros en tiempo de ejecución
- [ADR-0005](adr/0005-signed-self-update.md) Actualización automática firmada con reversión
- [ADR-0006](adr/0006-microsoft-store-and-mit.md) Distribución en la Microsoft Store y licencia MIT
