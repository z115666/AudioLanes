# ADR-0003 · Sondeo cada 1,5 s en lugar de callbacks COM

**Estado:** aceptada · 2026-11-23

**Contexto.** Core Audio ofrece notificaciones (`IAudioSessionNotification`, `IMMNotificationClient`) que llegan en hilos COM arbitrarios, exigen mantener objetos COM vivos y son fuente habitual de *deadlocks* y fugas.

**Decisión.** Instantánea completa cada 1,5 s en un hilo del *thread pool*; cada llamada crea y libera sus objetos COM (servicios sin estado COM).

**Consecuencias.** Código más simple y testeable; coste despreciable (unas decenas de llamadas COM por ciclo). Latencia máxima de 1,5 s para ver una app nueva o reaplicar una regla. Revisable si se añade icono en bandeja con la ventana oculta.
