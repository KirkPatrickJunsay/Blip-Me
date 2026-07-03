using BlipMe.Shared;

namespace BlipMe.App.Services;

public enum TransportState
{
    Disconnected,
    Connecting,
    Connected
}

/// <summary>
/// A source of <see cref="StatusEvent"/>s (MQTT today, BLE in Phase 3). Transports own their
/// own reconnect logic and simply raise <see cref="StatusReceived"/> as events arrive.
/// </summary>
public interface IStatusTransport
{
    /// <summary>Short display name, e.g. "MQTT" or "BLE".</summary>
    string Name { get; }

    TransportState State { get; }

    event EventHandler<StatusEvent>? StatusReceived;
    event EventHandler? StateChanged;

    Task StartAsync(CancellationToken ct);
    Task StopAsync();
}
