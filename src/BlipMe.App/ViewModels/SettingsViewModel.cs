using BlipMe.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BlipMe.App.ViewModels;

/// <summary>Which lifecycle states raise a notification, plus the battery-optimization exemption.</summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IBatteryOptimization _battery;

    [ObservableProperty] private bool _notifyBusy;
    [ObservableProperty] private bool _notifyWaiting;
    [ObservableProperty] private bool _notifyDone;

    [ObservableProperty] private bool _hapticsEnabled;
    [ObservableProperty] private bool _soundEnabled;

    [ObservableProperty] private bool _escalateWaiting;
    [ObservableProperty] private bool _quietHoursEnabled;
    [ObservableProperty] private TimeSpan _quietStart;
    [ObservableProperty] private TimeSpan _quietEnd;
    [ObservableProperty] private bool _quietAllowUrgent;

    [ObservableProperty] private string _batteryStatusText = string.Empty;
    [ObservableProperty] private bool _batteryExemptionNeeded;

    public SettingsViewModel(ISettingsService settings, IBatteryOptimization battery)
    {
        _settings = settings;
        _battery = battery;
        _notifyBusy = settings.NotifyBusy;
        _notifyWaiting = settings.NotifyWaiting;
        _notifyDone = settings.NotifyDone;
        _hapticsEnabled = settings.HapticsEnabled;
        _soundEnabled = settings.SoundEnabled;
        _escalateWaiting = settings.EscalateWaiting;
        _quietHoursEnabled = settings.QuietHoursEnabled;
        _quietStart = settings.QuietStart;
        _quietEnd = settings.QuietEnd;
        _quietAllowUrgent = settings.QuietAllowUrgent;
        RefreshBatteryStatus();
    }

    partial void OnNotifyBusyChanged(bool value) => _settings.NotifyBusy = value;
    partial void OnNotifyWaitingChanged(bool value) => _settings.NotifyWaiting = value;
    partial void OnNotifyDoneChanged(bool value) => _settings.NotifyDone = value;
    partial void OnHapticsEnabledChanged(bool value) => _settings.HapticsEnabled = value;
    partial void OnSoundEnabledChanged(bool value) => _settings.SoundEnabled = value;
    partial void OnEscalateWaitingChanged(bool value) => _settings.EscalateWaiting = value;
    partial void OnQuietHoursEnabledChanged(bool value) => _settings.QuietHoursEnabled = value;
    partial void OnQuietStartChanged(TimeSpan value) => _settings.QuietStart = value;
    partial void OnQuietEndChanged(TimeSpan value) => _settings.QuietEnd = value;
    partial void OnQuietAllowUrgentChanged(bool value) => _settings.QuietAllowUrgent = value;

    /// <summary>Re-check on each appearance so returning from the system dialog updates the UI.</summary>
    public void RefreshBatteryStatus()
    {
        var exempt = _battery.IsIgnoringBatteryOptimizations();
        BatteryExemptionNeeded = !exempt;
        BatteryStatusText = exempt
            ? "Unrestricted — reliable when the screen is off."
            : "Restricted — Android may delay notifications when the screen is off.";
    }

    [RelayCommand]
    private void RequestBatteryExemption()
    {
        _battery.RequestExemption();
    }
}
