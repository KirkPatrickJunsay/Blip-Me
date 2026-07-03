using BlipMe.Shared;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
using Plugin.LocalNotification.Core.Models.AndroidOption;

namespace BlipMe.App.Services;

/// <summary>Named IStatusNotifier to avoid clashing with Plugin.LocalNotification.INotificationService.</summary>
public interface IStatusNotifier
{
    void Show(StatusEvent ev);
}

/// <summary>
/// Raises a local notification per <see cref="StatusEvent"/>, routed to a per-state channel so
/// the user can tune importance/sound per state in Android settings. Channels are declared in
/// <see cref="Channels"/> and registered in MauiProgram.
/// </summary>
public sealed class NotificationService : IStatusNotifier
{
    // v2 channels are silent (no channel sound/vibration) — the app plays per-state
    // feedback itself via IFeedbackService, so it stays toggleable and distinct per state.
    public static class Channels
    {
        public const string Done = "claude_done_v2";
        public const string Waiting = "claude_waiting_v2";
        public const string Busy = "claude_busy_v2";
    }

    private int _nextId = 1000;

    public void Show(StatusEvent ev)
    {
        var (title, channel) = ev.State switch
        {
            ClaudeState.Done => ("Claude is done ✅", Channels.Done),
            ClaudeState.Waiting => ("Claude needs you ⏳", Channels.Waiting),
            ClaudeState.Busy => ("Claude is working…", Channels.Busy),
            _ => ("Claude", Channels.Done)
        };

        var subtitle = string.IsNullOrWhiteSpace(ev.Project)
            ? ev.TimestampUtc.ToLocalTime().ToString("t")
            : $"{ev.Project} · {ev.TimestampUtc.ToLocalTime():t}";

        var request = new NotificationRequest
        {
            NotificationId = System.Threading.Interlocked.Increment(ref _nextId),
            Title = title,
            Description = subtitle,
            Android = new AndroidOptions
            {
                ChannelId = channel,
                // Done/Waiting are alerting; Busy is quiet.
                Priority = ev.State == ClaudeState.Busy ? AndroidPriority.Low : AndroidPriority.High
            }
        };

        _ = LocalNotificationCenter.Current.Show(request);
    }
}
