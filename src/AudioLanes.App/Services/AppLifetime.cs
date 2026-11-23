using AudioLanes.Presentation;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace AudioLanes.App;

/// <summary>Closes the app on the UI thread (used to hand over to the installer).</summary>
internal sealed class AppLifetime(DispatcherQueue dispatcher) : IAppLifetime
{
    public void Shutdown() => dispatcher.TryEnqueue(() => Application.Current.Exit());
}
