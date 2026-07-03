using System.Collections.ObjectModel;
using BlipMe.App.Services;
using BlipMe.Shared;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Dispatching;

namespace BlipMe.App.ViewModels;

public sealed class TransportIndicator
{
    public string Name { get; init; } = "";
    public string StatusText { get; init; } = "";
    public Color Color { get; init; } = Colors.Gray;
}

public partial class HomeViewModel : ObservableObject
{
    private readonly ConnectionManager _manager;
    private readonly IForegroundServiceController? _service;

    [ObservableProperty] private string _stateText = "Idle";
    [ObservableProperty] private Color _stateColor = Colors.Gray;
    [ObservableProperty] private string _stateImage = "state_idle.png";
    [ObservableProperty] private string _shipImage = "ship_idle.png";
    [ObservableProperty] private string _statusGlyph = "💤";
    [ObservableProperty] private string _statusDetail = "Waiting for the first update";
    [ObservableProperty] private string _animationKey = "idle";
    [ObservableProperty] private string _projectText = string.Empty;
    [ObservableProperty] private string _lastEventText = "No events yet";
    [ObservableProperty] private ObservableCollection<TransportIndicator> _transports = new();

    private readonly IDispatcherTimer? _timer;

    public HomeViewModel(ConnectionManager manager, IServiceProvider services)
    {
        _manager = manager;
        _service = services.GetService<IForegroundServiceController>();
        _manager.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(Refresh);

        // ticks the live "working for 4m 12s" elapsed detail
        _timer = Application.Current?.Dispatcher.CreateTimer();
        if (_timer is not null)
        {
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += (_, _) => UpdateDetail();
            _timer.Start();
        }

        Refresh();
    }

    /// <summary>Called from the page's OnAppearing: ask for notification permission and start the service.</summary>
    [RelayCommand]
    private async Task StartAsync()
    {
        // Notifications (Android 13+) and Bluetooth (Android 12+) must be granted before the
        // foreground service starts, so BLE can scan/connect.
        await EnsureAsync<Permissions.PostNotifications>();
        await EnsureAsync<Permissions.Bluetooth>();

        _service?.Start();
        Refresh();
    }

    /// <summary>Opening the app counts as acknowledging a pending "needs you" — stops re-alerts.</summary>
    public void Acknowledge() => _manager.Acknowledge();

    private static async Task EnsureAsync<T>() where T : Permissions.BasePermission, new()
    {
        if (await Permissions.CheckStatusAsync<T>() != PermissionStatus.Granted)
            await Permissions.RequestAsync<T>();
    }

    private void Refresh()
    {
        var cur = _manager.Current;
        if (cur is not null)
        {
            StateText = cur.State switch
            {
                ClaudeState.Busy => "Working…",
                ClaudeState.Waiting => "Needs you",
                ClaudeState.Done => "Done",
                _ => "Idle"
            };
            StateColor = ColorForState(cur.State);
            StateImage = cur.State switch
            {
                ClaudeState.Busy => "state_busy.png",
                ClaudeState.Waiting => "state_waiting.png",
                ClaudeState.Done => "state_done.png",
                _ => "state_idle.png"
            };
            ShipImage = cur.State switch
            {
                ClaudeState.Busy => "ship_busy.png",
                ClaudeState.Waiting => "ship_waiting.png",
                ClaudeState.Done => "ship_done.png",
                _ => "ship_idle.png"
            };
            AnimationKey = cur.State switch
            {
                ClaudeState.Busy => "busy",
                ClaudeState.Waiting => "waiting",
                ClaudeState.Done => "done",
                _ => "idle"
            };
            StatusGlyph = cur.State switch
            {
                ClaudeState.Busy => "⚙️",
                ClaudeState.Waiting => "⏳",
                ClaudeState.Done => "✅",
                _ => "💤"
            };
            ProjectText = cur.Project ?? string.Empty;
            LastEventText = $"Last update {cur.TimestampUtc.ToLocalTime():g}";
        }
        UpdateDetail();

        var indicators = _manager.Transports.Select(t => new TransportIndicator
        {
            Name = t.Name,
            StatusText = t.State.ToString(),
            Color = t.State == TransportState.Connected ? Success
                  : t.State == TransportState.Connecting ? Warn
                  : Danger
        });
        Transports = new ObservableCollection<TransportIndicator>(indicators);
    }

    // Live "working for 4m 12s" detail, refreshed every second by the timer.
    private void UpdateDetail()
    {
        var cur = _manager.Current;
        if (cur is null) { StatusDetail = "Waiting for the first update"; return; }
        var span = DateTimeOffset.UtcNow - cur.TimestampUtc;
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        string proj = string.IsNullOrWhiteSpace(cur.Project) ? "" : $"{cur.Project} · ";
        StatusDetail = cur.State switch
        {
            ClaudeState.Busy => $"{proj}working for {Fmt(span)}",
            ClaudeState.Waiting => $"{proj}waiting {Fmt(span)}",
            ClaudeState.Done => $"{proj}done at {cur.TimestampUtc.ToLocalTime():t}",
            _ => "No task yet"
        };
    }

    private static string Fmt(TimeSpan s) =>
        s.TotalHours >= 1 ? $"{(int)s.TotalHours}h {s.Minutes}m"
        : s.TotalMinutes >= 1 ? $"{s.Minutes}m {s.Seconds}s"
        : $"{s.Seconds}s";

    // Palette (kept in sync with Resources/Styles/Theme.xaml)
    private static readonly Color Info = Color.FromArgb("#3B82F6");
    private static readonly Color Warn = Color.FromArgb("#F59E0B");
    private static readonly Color Success = Color.FromArgb("#22C55E");
    private static readonly Color Danger = Color.FromArgb("#EF4444");

    private static Color ColorForState(ClaudeState state) => state switch
    {
        ClaudeState.Busy => Info,
        ClaudeState.Waiting => Warn,
        ClaudeState.Done => Success,
        _ => Color.FromArgb("#61708A")
    };
}
