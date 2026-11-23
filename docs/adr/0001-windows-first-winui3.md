# ADR-0001 · Windows primero, C# + WinUI 3

**Estado:** aceptada · 2026-11-23

**Contexto.** Windows permite fijar la salida de cada proceso (lo usa Configuración › Sonido › Volumen de aplicaciones). macOS no lo ofrece: habría que capturar cada proceso con *process taps* de Core Audio (macOS 14.4+) y reenviarlo a otro dispositivo, con permisos de captura y latencia añadida.

**Decisión.** Versión 0.x solo para Windows, en C#/.NET 8 con WinUI 3 (Windows App SDK), aplicación sin empaquetar y autocontenida.

**Consecuencias.** UI nativa Fluent (Mica, tema, accesibilidad). El núcleo (`Core`, `Presentation`) es multiplataforma y reutilizable si se añade un *backend* macOS en Swift en el futuro.
