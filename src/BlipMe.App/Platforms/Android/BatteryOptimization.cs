using Android.Content;
using Android.OS;
using Android.Provider;
using BlipMe.App.Services;
using Microsoft.Maui.ApplicationModel;

namespace BlipMe.App.Platforms.Android;

public sealed class BatteryOptimization : IBatteryOptimization
{
    public bool IsIgnoringBatteryOptimizations()
    {
        var context = global::Android.App.Application.Context;
        var power = (PowerManager?)context.GetSystemService(Context.PowerService);
        return power?.IsIgnoringBatteryOptimizations(context.PackageName!) ?? true;
    }

    public void RequestExemption()
    {
        if (IsIgnoringBatteryOptimizations()) return;

        var context = global::Android.App.Application.Context;
        var intent = new Intent(Settings.ActionRequestIgnoreBatteryOptimizations,
            global::Android.Net.Uri.Parse($"package:{context.PackageName}"));

        // Prefer the visible activity; fall back to a new-task intent from app context.
        var activity = Platform.CurrentActivity;
        if (activity is not null)
        {
            activity.StartActivity(intent);
        }
        else
        {
            intent.AddFlags(ActivityFlags.NewTask);
            context.StartActivity(intent);
        }
    }
}
