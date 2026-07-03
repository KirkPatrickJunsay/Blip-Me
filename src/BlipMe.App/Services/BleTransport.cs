using System.Text;
using BlipMe.Shared;
using Microsoft.Extensions.Logging;
using Plugin.BLE;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.Contracts;
using Plugin.BLE.Abstractions.EventArgs;

namespace BlipMe.App.Services;

/// <summary>
/// BLE central: scans for the Mac bridge's service, connects, and subscribes to the status
/// characteristic. Each notification carries a <see cref="StatusEvent"/> as JSON. Re-scans and
/// reconnects automatically when the link drops. Works with WiFi off (direct Mac↔phone link).
/// </summary>
public sealed class BleTransport : IStatusTransport
{
    private readonly ILogger<BleTransport> _log;
    private readonly IBluetoothLE _ble;
    private readonly IAdapter _adapter;
    private readonly Guid _serviceUuid = new(Protocol.BleServiceUuid);
    private readonly Guid _charUuid = new(Protocol.BleStatusCharacteristicUuid);

    private IDevice? _device;
    private ICharacteristic? _characteristic;
    private CancellationTokenSource? _cts;
    private TransportState _state = TransportState.Disconnected;

    public string Name => "BLE";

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

    public BleTransport(ILogger<BleTransport> log)
    {
        _log = log;
        _ble = CrossBluetoothLE.Current;
        _adapter = _ble.Adapter;
        _adapter.DeviceDiscovered += OnDeviceDiscovered;
        _adapter.DeviceDisconnected += OnDeviceLost;
        _adapter.DeviceConnectionLost += OnDeviceLost;
    }

    public Task StartAsync(CancellationToken ct)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _ = Task.Run(() => ScanLoopAsync(_cts.Token));
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        _cts?.Cancel();
        try { if (_adapter.IsScanning) await _adapter.StopScanningForDevicesAsync(); } catch { /* ignore */ }
        try { if (_device is not null) await _adapter.DisconnectDeviceAsync(_device); } catch { /* ignore */ }
        State = TransportState.Disconnected;
    }

    private async Task ScanLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (_characteristic is null && _ble.State == BluetoothState.On && !_adapter.IsScanning)
            {
                try
                {
                    State = TransportState.Connecting;
                    await _adapter.StartScanningForDevicesAsync(
                        new ScanFilterOptions { ServiceUuids = new[] { _serviceUuid } },
                        cancellationToken: ct);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "BLE scan failed");
                    State = TransportState.Disconnected;
                }
            }

            try { await Task.Delay(TimeSpan.FromSeconds(8), ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async void OnDeviceDiscovered(object? sender, DeviceEventArgs e)
    {
        if (_characteristic is not null) return;
        try
        {
            await _adapter.StopScanningForDevicesAsync();
            _device = e.Device;
            await _adapter.ConnectToDeviceAsync(_device);

            var service = await _device.GetServiceAsync(_serviceUuid);
            var ch = service is null ? null : await service.GetCharacteristicAsync(_charUuid);
            if (ch is null)
            {
                State = TransportState.Disconnected;
                return;
            }

            ch.ValueUpdated += OnValueUpdated;
            await ch.StartUpdatesAsync();
            _characteristic = ch;
            State = TransportState.Connected;
            _log.LogInformation("BLE connected to {Device}", _device.Name);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "BLE connect failed");
            State = TransportState.Disconnected;
        }
    }

    private void OnValueUpdated(object? sender, CharacteristicUpdatedEventArgs e)
    {
        var bytes = e.Characteristic.Value;
        if (bytes is null || bytes.Length == 0) return;

        var payload = Encoding.UTF8.GetString(bytes);
        var ev = StatusEvent.FromJson(payload);
        if (ev is not null)
            StatusReceived?.Invoke(this, ev);
        else if (StatusEvent.TryParseState(payload, out var state))
            StatusReceived?.Invoke(this, new StatusEvent(state));
    }

    private void OnDeviceLost(object? sender, DeviceEventArgs e)
    {
        if (_characteristic is not null)
        {
            try { _characteristic.ValueUpdated -= OnValueUpdated; } catch { /* ignore */ }
        }
        _characteristic = null;
        _device = null;
        State = TransportState.Disconnected;
        // ScanLoopAsync resumes scanning on its next tick.
    }
}
