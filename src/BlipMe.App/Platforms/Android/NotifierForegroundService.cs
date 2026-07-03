using Android.App;
using Android.Content;
using Android.OS;
using AndroidPM = Android.Content.PM;
using BlipMe.App.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BlipMe.App.Platforms.Android;

/// <summary>
/// Long-running foreground service that keeps the process (and its transports) alive while the
/// app is backgrounded or the screen is off. Resolves the singleton <see cref="ConnectionManager"/>
/// from the MAUI DI container and drives its lifecycle.
/// </summary>
// Phase 1 declares only DataSync (needs no runtime permission). Phase 3 adds
// TypeConnectedDevice once BLUETOOTH_CONNECT is requested, or startForeground throws.
[Service(
    Exported = false,
    ForegroundServiceType = AndroidPM.ForegroundService.TypeDataSync)]
public sealed class NotifierForegroundService : Service
{
    public const string ChannelId = "claude_service";
    private const int NotificationId = 7000;
    private const string WakeLockTag = "BlipMe::TransportWakeLock";

    private ConnectionManager? _manager;
    private PowerManager.WakeLock? _wakeLock;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        CreateServiceChannel();
        StartForeground(NotificationId, BuildOngoingNotification());
        AcquireWakeLock();

        _manager ??= IPlatformApplication.Current?.Services.GetService<ConnectionManager>();
        _ = _manager?.StartAsync(CancellationToken.None);

        // Restart if the OS kills us for resources.
        return StartCommandResult.Sticky;
    }

    public override void OnDestroy()
    {
        _ = _manager?.StopAsync();
        ReleaseWakeLock();
        base.OnDestroy();
    }

    // A partial wake lock keeps the CPU available so the transports can receive and post a
    // notification promptly even with the screen off. The foreground notification justifies it.
    private void AcquireWakeLock()
    {
        if (_wakeLock is not null) return;
        var power = (PowerManager?)GetSystemService(PowerService);
        _wakeLock = power?.NewWakeLock(WakeLockFlags.Partial, WakeLockTag);
        _wakeLock?.SetReferenceCounted(false);
        _wakeLock?.Acquire();
    }

    private void ReleaseWakeLock()
    {
        try { if (_wakeLock?.IsHeld == true) _wakeLock.Release(); }
        catch { /* ignore */ }
        _wakeLock = null;
    }

    private Notification BuildOngoingNotification()
    {
        var builder = new Notification.Builder(this, ChannelId)
            .SetContentTitle("Blip Me")
            .SetContentText("Listening for task updates")
            .SetSmallIcon(Resource.Drawable.notification_icon)
            .SetOngoing(true);
        return builder.Build();
    }

    private void CreateServiceChannel()
    {
        var manager = (NotificationManager?)GetSystemService(NotificationService);
        if (manager?.GetNotificationChannel(ChannelId) != null) return;

        var channel = new NotificationChannel(
            ChannelId, "Blip Me service", NotificationImportance.Low)
        {
            Description = "Keeps the connection to your Mac alive."
        };
        manager?.CreateNotificationChannel(channel);
    }

    // --- start/stop helpers used by the shared IForegroundServiceController ---

    public static void Start(Context context)
    {
        var intent = new Intent(context, typeof(NotifierForegroundService));
        context.StartForegroundService(intent);
    }

    public static void Stop(Context context)
    {
        var intent = new Intent(context, typeof(NotifierForegroundService));
        context.StopService(intent);
    }
}
