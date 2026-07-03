using Android.Content;
using Android.Media;
using Android.OS;
using BlipMe.App.Services;
using BlipMe.Shared;

namespace BlipMe.App.Platforms.Android;

public sealed class FeedbackService : IFeedbackService
{
    private readonly ISettingsService _settings;

    public FeedbackService(ISettingsService settings) => _settings = settings;

    public void Play(ClaudeState state)
    {
        var ctx = global::Android.App.Application.Context;
        if (_settings.HapticsEnabled) Vibrate(ctx, state);
        // Busy is a low-signal state — no sound even when enabled.
        if (_settings.SoundEnabled && state != ClaudeState.Busy) PlaySound(ctx);
    }

    private static void Vibrate(Context ctx, ClaudeState state)
    {
        // distinct tactile signature per state
        long[] pattern = state switch
        {
            ClaudeState.Waiting => new long[] { 0, 120, 90, 120, 90, 120 }, // insistent triple
            ClaudeState.Done => new long[] { 0, 55 },                        // gentle single
            ClaudeState.Busy => new long[] { 0, 25 },                        // subtle tick
            _ => new long[] { 0, 40 }
        };
        try
        {
            var v = GetVibrator(ctx);
            if (v is null || !v.HasVibrator) return;
            v.Vibrate(VibrationEffect.CreateWaveform(pattern, -1));
        }
        catch { /* best-effort */ }
    }

    private static Vibrator? GetVibrator(Context ctx)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            var vm = (VibratorManager?)ctx.GetSystemService(Context.VibratorManagerService);
            return vm?.DefaultVibrator;
        }
#pragma warning disable CA1422 // pre-31 fallback
        return (Vibrator?)ctx.GetSystemService(Context.VibratorService);
#pragma warning restore CA1422
    }

    private static void PlaySound(Context ctx)
    {
        try
        {
            var uri = RingtoneManager.GetDefaultUri(RingtoneType.Notification);
            using var rt = RingtoneManager.GetRingtone(ctx, uri);
            rt?.Play();
        }
        catch { /* best-effort */ }
    }
}
