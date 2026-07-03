namespace BlipMe.App.Services;

/// <summary>Starts/stops the platform background worker that keeps transports alive.</summary>
public interface IForegroundServiceController
{
    void Start();
    void Stop();
}
