using BlipMe.Shared;
using Microsoft.Extensions.Logging;

namespace BlipMe.App.Services;

/// <summary>
/// Singleton that owns every transport, de-duplicates events arriving over more than one path
/// (BLE + MQTT can both deliver the same hook), and fans results out to notifications, history,
/// and the UI. Started/stopped by the Android foreground service.
/// </summary>
public sealed class ConnectionManager
{
    // Same state arriving within this window (over any transport) is treated as one event.
    private static readonly TimeSpan DedupeWindow = TimeSpan.FromSeconds(3);

    private readonly IReadOnlyList<IStatusTransport> _transports;
    private readonly IStatusNotifier _notifications;
    private readonly ISettingsService _settings;
    private readonly IHistoryStore _history;
    private readonly IFeedbackService _feedback;
    private readonly ILogger<ConnectionManager> _log;

    private readonly object _gate = new();
    private ClaudeState? _lastState;
    private DateTimeOffset _lastAt;
    private bool _started;
    private CancellationTokenSource? _escalateCts;

    public StatusEvent? Current { get; private set; }

    /// <summary>Raised (on an arbitrary thread) whenever <see cref="Current"/> or any transport state changes.</summary>
    public event EventHandler? Changed;

    public ConnectionManager(
        IEnumerable<IStatusTransport> transports,
        IStatusNotifier notifications,
        ISettingsService settings,
        IHistoryStore history,
        IFeedbackService feedback,
        ILogger<ConnectionManager> log)
    {
        _transports = transports.ToList();
        _notifications = notifications;
        _settings = settings;
        _history = history;
        _feedback = feedback;
        _log = log;

        foreach (var t in _transports)
        {
            t.StatusReceived += OnStatusReceived;
            t.StateChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<IStatusTransport> Transports => _transports;

    public async Task StartAsync(CancellationToken ct)
    {
        if (_started) return;
        _started = true;
        foreach (var t in _transports)
        {
            try { await t.StartAsync(ct); }
            catch (Exception ex) { _log.LogWarning(ex, "Transport {Name} failed to start", t.Name); }
        }
    }

    public async Task StopAsync()
    {
        if (!_started) return;
        _started = false;
        foreach (var t in _transports)
        {
            try { await t.StopAsync(); }
            catch (Exception ex) { _log.LogWarning(ex, "Transport {Name} failed to stop", t.Name); }
        }
    }

    private void OnStatusReceived(object? sender, StatusEvent ev)
    {
        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            if (_lastState == ev.State && (now - _lastAt) < DedupeWindow)
            {
                _log.LogDebug("Deduped {State} from {Transport}", ev.State, (sender as IStatusTransport)?.Name);
                return;
            }
            _lastState = ev.State;
            _lastAt = now;
        }

        Current = ev;
        _history.Add(ev);
        CancelEscalation();

        if (_settings.ShouldNotify(ev.State))
        {
            _notifications.Show(ev);
            if (!SuppressedByQuiet(ev.State))
                _feedback.Play(ev.State);

            // Keep nudging the user until they look, for the time-sensitive "needs you" state.
            if (ev.State == ClaudeState.Waiting && _settings.EscalateWaiting)
                StartEscalation();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Called when the user opens the app — stops any pending re-alerts.</summary>
    public void Acknowledge() => CancelEscalation();

    private bool SuppressedByQuiet(ClaudeState state) =>
        _settings.IsInQuietHours(DateTime.Now) &&
        !(state == ClaudeState.Waiting && _settings.QuietAllowUrgent);

    private void StartEscalation()
    {
        lock (_gate)
        {
            _escalateCts?.Cancel();
            _escalateCts = new CancellationTokenSource();
            _ = EscalateLoopAsync(_escalateCts.Token);
        }
    }

    private void CancelEscalation()
    {
        lock (_gate)
        {
            _escalateCts?.Cancel();
            _escalateCts = null;
        }
    }

    private async Task EscalateLoopAsync(CancellationToken ct)
    {
        int[] delaysSec = { 30, 45, 60 };
        try
        {
            foreach (var d in delaysSec)
            {
                await Task.Delay(TimeSpan.FromSeconds(d), ct);
                if (ct.IsCancellationRequested) return;
                if (Current is not { State: ClaudeState.Waiting } ev) return;

                _notifications.Show(ev); // re-raise the heads-up
                if (!SuppressedByQuiet(ClaudeState.Waiting))
                    _feedback.Play(ClaudeState.Waiting);
            }
        }
        catch (TaskCanceledException) { }
    }
}
