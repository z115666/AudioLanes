# ADR-0004 · Sin dependencias de terceros en tiempo de ejecución

**Estado:** aceptada · 2026-11-23

**Decisión.** Solo .NET y Windows App SDK (Microsoft). MVVM propio mínimo (`ObservableObject`, `AsyncRelayCommand`) e interop Core Audio propia en lugar de NAudio/CommunityToolkit.

**Motivo.** Menor superficie de cadena de suministro. Las dependencias de test (xUnit, coverlet) no se distribuyen. Dependabot vigila NuGet y GitHub Actions; el CI falla ante cualquier paquete vulnerable.
