namespace AudioLanes.Presentation;

/// <summary>Lets view models close the app (needed to hand over to the installer).</summary>
public interface IAppLifetime
{
    void Shutdown();
}
