using Android.App;
using Android.Content;

namespace BlipMe.App.Platforms.Android;

/// <summary>
/// Restarts the foreground service after a device reboot so notifications resume without the user
/// having to open the app. Some OEMs still require the app to be exempt from battery optimization
/// for this to fire reliably.
/// </summary>
[BroadcastReceiver(Enabled = true, Exported = true, DirectBootAware = false)]
[IntentFilter(new[] { Intent.ActionBootCompleted, Intent.ActionLockedBootCompleted })]
public sealed class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent?.Action is not (Intent.ActionBootCompleted or Intent.ActionLockedBootCompleted))
            return;

        try { NotifierForegroundService.Start(context); }
        catch { /* background-start limits on some OSes; user opening the app recovers */ }
    }
}
