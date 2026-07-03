using BlipMe.Shared;
using Microsoft.Maui.Storage;

namespace BlipMe.App.Services;

/// <summary>
/// User-configurable settings, persisted via <see cref="Preferences"/>. Defaults come from
/// <see cref="Protocol"/> so a fresh install already points at the existing broker.
/// </summary>
public interface ISettingsService
{
    string MqttHost { get; set; }
    int MqttPort { get; set; }
    string MqttTopic { get; set; }

    bool NotifyBusy { get; set; }
    bool NotifyWaiting { get; set; }
    bool NotifyDone { get; set; }

    bool HapticsEnabled { get; set; }
    bool SoundEnabled { get; set; }

    bool EscalateWaiting { get; set; }
    bool QuietHoursEnabled { get; set; }
    TimeSpan QuietStart { get; set; }
    TimeSpan QuietEnd { get; set; }
    bool QuietAllowUrgent { get; set; }

    bool ShouldNotify(ClaudeState state);

    /// <summary>True when <paramref name="now"/> falls inside the configured quiet-hours window.</summary>
    bool IsInQuietHours(DateTime now);
}

public sealed class SettingsService : ISettingsService
{
    private const string KeyHost = "mqtt_host";
    private const string KeyPort = "mqtt_port";
    private const string KeyTopic = "mqtt_topic";
    private const string KeyBusy = "notify_busy";
    private const string KeyWaiting = "notify_waiting";
    private const string KeyDone = "notify_done";
    private const string KeyHaptics = "haptics_enabled";
    private const string KeySound = "sound_enabled";
    private const string KeyEscalate = "escalate_waiting";
    private const string KeyQuietOn = "quiet_enabled";
    private const string KeyQuietStart = "quiet_start_min";
    private const string KeyQuietEnd = "quiet_end_min";
    private const string KeyQuietUrgent = "quiet_allow_urgent";

    public string MqttHost
    {
        get => Preferences.Get(KeyHost, Protocol.DefaultMqttHost);
        set => Preferences.Set(KeyHost, value);
    }

    public int MqttPort
    {
        get => Preferences.Get(KeyPort, Protocol.DefaultMqttPort);
        set => Preferences.Set(KeyPort, value);
    }

    public string MqttTopic
    {
        get => Preferences.Get(KeyTopic, Protocol.DefaultMqttTopic);
        set => Preferences.Set(KeyTopic, value);
    }

    // Busy is off by default (it fires on every prompt — noisy); Waiting/Done on.
    public bool NotifyBusy
    {
        get => Preferences.Get(KeyBusy, false);
        set => Preferences.Set(KeyBusy, value);
    }

    public bool NotifyWaiting
    {
        get => Preferences.Get(KeyWaiting, true);
        set => Preferences.Set(KeyWaiting, value);
    }

    public bool NotifyDone
    {
        get => Preferences.Get(KeyDone, true);
        set => Preferences.Set(KeyDone, value);
    }

    public bool HapticsEnabled
    {
        get => Preferences.Get(KeyHaptics, true);
        set => Preferences.Set(KeyHaptics, value);
    }

    public bool SoundEnabled
    {
        get => Preferences.Get(KeySound, true);
        set => Preferences.Set(KeySound, value);
    }

    public bool EscalateWaiting
    {
        get => Preferences.Get(KeyEscalate, true);
        set => Preferences.Set(KeyEscalate, value);
    }

    public bool QuietHoursEnabled
    {
        get => Preferences.Get(KeyQuietOn, false);
        set => Preferences.Set(KeyQuietOn, value);
    }

    public TimeSpan QuietStart
    {
        get => TimeSpan.FromMinutes(Preferences.Get(KeyQuietStart, 22 * 60));
        set => Preferences.Set(KeyQuietStart, (int)value.TotalMinutes);
    }

    public TimeSpan QuietEnd
    {
        get => TimeSpan.FromMinutes(Preferences.Get(KeyQuietEnd, 7 * 60));
        set => Preferences.Set(KeyQuietEnd, (int)value.TotalMinutes);
    }

    public bool QuietAllowUrgent
    {
        get => Preferences.Get(KeyQuietUrgent, true);
        set => Preferences.Set(KeyQuietUrgent, value);
    }

    public bool ShouldNotify(ClaudeState state) => state switch
    {
        ClaudeState.Busy => NotifyBusy,
        ClaudeState.Waiting => NotifyWaiting,
        ClaudeState.Done => NotifyDone,
        _ => true
    };

    public bool IsInQuietHours(DateTime now)
    {
        if (!QuietHoursEnabled) return false;
        var t = now.TimeOfDay;
        var s = QuietStart;
        var e = QuietEnd;
        if (s == e) return false;
        return s < e ? (t >= s && t < e)   // same-day window
                     : (t >= s || t < e);  // overnight window
    }
}
