using BlipMe.Shared;
using Microsoft.Extensions.Logging;
using MQTTnet;

namespace BlipMe.App.Services;

/// <summary>
/// Subscribes to the existing broker/topic and turns each bare payload ("busy"/"waiting"/"done")
/// into a <see cref="StatusEvent"/>. Reconnects automatically on drop with a fixed backoff.
/// </summary>
public sealed class MqttTransport : IStatusTransport
{
    private readonly ISettingsService _settings;
    private readonly ILogger<MqttTransport> _log;
    private readonly IMqttClient _client;

    private CancellationTokenSource? _cts;
    private TransportState _state = TransportState.Disconnected;

    public string Name => "MQTT";

    public TransportState State
    {
        get => _state;
        private set
        {
            if (_state == value) return;
            _state = value;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler<StatusEvent>? StatusReceived;
    public event EventHandler? StateChanged;

    public MqttTransport(ISettingsService settings, ILogger<MqttTransport> log)
    {
        _settings = settings;
        _log = log;
        _client = new MqttClientFactory().CreateMqttClient();
        _client.ApplicationMessageReceivedAsync += OnMessageAsync;
        _client.DisconnectedAsync += OnDisconnectedAsync;
    }

    public Task StartAsync(CancellationToken ct)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _ = Task.Run(() => ConnectLoopAsync(_cts.Token));
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        _cts?.Cancel();
        try { await _client.DisconnectAsync(); } catch { /* ignore */ }
        State = TransportState.Disconnected;
    }

    private async Task ConnectLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (!_client.IsConnected)
            {
                try
                {
                    State = TransportState.Connecting;
                    var options = new MqttClientOptionsBuilder()
                        .WithTcpServer(_settings.MqttHost, _settings.MqttPort)
                        .WithCleanSession()
                        .Build();

                    await _client.ConnectAsync(options, ct);
                    await _client.SubscribeAsync(_settings.MqttTopic, cancellationToken: ct);
                    State = TransportState.Connected;
                    _log.LogInformation("MQTT connected to {Host}:{Port}, topic {Topic}",
                        _settings.MqttHost, _settings.MqttPort, _settings.MqttTopic);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    State = TransportState.Disconnected;
                    _log.LogWarning(ex, "MQTT connect failed; retrying");
                }
            }

            try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs e)
    {
        State = TransportState.Disconnected;
        // ConnectLoopAsync will reconnect on its next tick.
        return Task.CompletedTask;
    }

    private Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        var payload = e.ApplicationMessage.ConvertPayloadToString();
        if (StatusEvent.TryParseState(payload, out var state))
            StatusReceived?.Invoke(this, new StatusEvent(state));
        else
            _log.LogDebug("Ignoring unrecognized MQTT payload: {Payload}", payload);
        return Task.CompletedTask;
    }
}
