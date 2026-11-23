# ADR-0002 · Uso de la API no documentada `AudioPolicyConfig`

**Estado:** aceptada · 2026-11-23

**Contexto.** No existe API pública para elegir la salida de otro proceso. Windows expone la fábrica de activación `Windows.Media.Internal.AudioPolicyConfig` (método `SetPersistedDefaultAudioEndpoint`), la misma que usa la página de Configuración y herramientas conocidas como EarTrumpet.

**Decisión.**
- Toda la interacción está aislada en `AudioPolicyConfig.cs`.
- Se llama por posición de *vtable* (no por *runtime marshalling*), con dos IID conocidos (Windows 10 1803–21H1 y 21H2+/11).
- **Detección de capacidad**: al arrancar se lee la preferencia del propio proceso; si falla, la función se desactiva y la UI lo indica (RNF-07).
- Los valores devueltos se validan con lista blanca antes de usarse.

**Riesgos.** Microsoft puede cambiar la interfaz sin aviso. Mitigación: detección al arranque, degradación controlada, CI en `windows-latest` y prueba manual tras cada actualización grande de Windows (TESTING.md).
