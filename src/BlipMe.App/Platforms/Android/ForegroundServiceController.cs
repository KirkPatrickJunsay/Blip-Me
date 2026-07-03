using BlipMe.App.Services;

namespace BlipMe.App.Platforms.Android;

public sealed class ForegroundServiceController : IForegroundServiceController
{
    public void Start() => NotifierForegroundService.Start(global::Android.App.Application.Context);
    public void Stop() => NotifierForegroundService.Stop(global::Android.App.Application.Context);
}
