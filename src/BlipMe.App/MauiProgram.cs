using BlipMe.App.Services;
using BlipMe.App.ViewModels;
using BlipMe.App.Views;
using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models.AndroidOption;

namespace BlipMe.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseLocalNotification(ConfigureNotifications)
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		RegisterServices(builder.Services);

#if ANDROID
		// Remove the native EditText underline so Entries sit cleanly inside our rounded input borders.
		Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, view) =>
		{
			handler.PlatformView.BackgroundTintList =
				Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
		});
#endif

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}

	private static void ConfigureNotifications(ILocalNotificationBuilder config)
	{
#if ANDROID
		config.AddAndroid(android =>
		{
			// Channels are silent — the app plays per-state sound/haptics itself (see FeedbackService).
			android.AddChannel(new AndroidNotificationChannelRequest
			{
				Id = NotificationService.Channels.Done,
				Name = "Task done",
				Description = "Claude finished a task",
				Importance = AndroidImportance.High,
				EnableSound = false,
				EnableVibration = false
			});
			android.AddChannel(new AndroidNotificationChannelRequest
			{
				Id = NotificationService.Channels.Waiting,
				Name = "Needs you",
				Description = "Claude is waiting for input or permission",
				Importance = AndroidImportance.High,
				EnableSound = false,
				EnableVibration = false
			});
			android.AddChannel(new AndroidNotificationChannelRequest
			{
				Id = NotificationService.Channels.Busy,
				Name = "Working",
				Description = "Claude started working on a task",
				Importance = AndroidImportance.Low,
				EnableSound = false,
				EnableVibration = false
			});
		});
#endif
	}

	private static void RegisterServices(IServiceCollection services)
	{
		// Core singletons
		services.AddSingleton<ISettingsService, SettingsService>();
		services.AddSingleton<IHistoryStore, HistoryStore>();
		services.AddSingleton<IStatusNotifier, NotificationService>();

		// Transports — hybrid: MQTT (WiFi) + BLE (off-WiFi). ConnectionManager de-dupes across both.
		services.AddSingleton<IStatusTransport, MqttTransport>();
		services.AddSingleton<IStatusTransport, BleTransport>();

		services.AddSingleton<ConnectionManager>();

#if ANDROID
		services.AddSingleton<IForegroundServiceController, Platforms.Android.ForegroundServiceController>();
		services.AddSingleton<IBatteryOptimization, Platforms.Android.BatteryOptimization>();
		services.AddSingleton<IFeedbackService, Platforms.Android.FeedbackService>();
#else
		services.AddSingleton<IBatteryOptimization, NoopBatteryOptimization>();
		services.AddSingleton<IFeedbackService, NoopFeedbackService>();
#endif

		// ViewModels
		services.AddSingleton<HomeViewModel>();
		services.AddTransient<SetupViewModel>();
		services.AddTransient<SettingsViewModel>();
		services.AddSingleton<HistoryViewModel>();

		// Pages
		services.AddSingleton<HomePage>();
		services.AddTransient<SetupPage>();
		services.AddTransient<SettingsPage>();
		services.AddSingleton<HistoryPage>();
	}
}
