using BlipMe.Shared;
using CoreBluetooth;
using Foundation;

namespace BlipMe.Bridge.Mac;

/// <summary>
/// BLE peripheral (GATT server). Advertises one service with a single Read+Notify "status"
/// characteristic. <see cref="Publish"/> updates the characteristic value (a StatusEvent JSON) and
/// notifies subscribed centrals (the phone). A late-connecting central can Read the last value.
/// </summary>
public sealed class BlePeripheral : CBPeripheralManagerDelegate
{
    private readonly Action<string> _onStatus;
    private readonly CBPeripheralManager _manager;
    private readonly CBUUID _serviceUuid = CBUUID.FromString(Protocol.BleServiceUuid);
    private readonly CBUUID _charUuid = CBUUID.FromString(Protocol.BleStatusCharacteristicUuid);

    private CBMutableCharacteristic? _characteristic;
    private NSData _lastValue = NSData.FromString("{}", NSStringEncoding.UTF8);
    private bool _serviceAdded;

    public BlePeripheral(Action<string> onStatus)
    {
        _onStatus = onStatus;
        _manager = new CBPeripheralManager(this, null);
    }

    public override void StateUpdated(CBPeripheralManager peripheral)
    {
        if (peripheral.State == CBManagerState.PoweredOn)
            SetupService();
        else
            _onStatus($"Claude — BT {peripheral.State}");
    }

    private void SetupService()
    {
        if (_serviceAdded) return;

        _characteristic = new CBMutableCharacteristic(
            _charUuid,
            CBCharacteristicProperties.Read | CBCharacteristicProperties.Notify,
            null, // Notify characteristics must not carry a cached value
            CBAttributePermissions.Readable);

        var service = new CBMutableService(_serviceUuid, true)
        {
            Characteristics = new CBCharacteristic[] { _characteristic }
        };

        _manager.AddService(service);
        _serviceAdded = true;
    }

    public override void ServiceAdded(CBPeripheralManager peripheral, CBService service, NSError? error)
    {
        if (error is not null)
        {
            _onStatus("Claude — service error");
            return;
        }

        _manager.StartAdvertising(new StartAdvertisingOptions
        {
            LocalName = "BlipMe",
            ServicesUUID = new[] { _serviceUuid }
        });
        _onStatus("Claude ⚪ (advertising)");
    }

    public override void ReadRequestReceived(CBPeripheralManager peripheral, CBATTRequest request)
    {
        request.Value = _lastValue;
        peripheral.RespondToRequest(request, CBATTError.Success);
    }

    /// <summary>Push a new status to any subscribed central and cache it for later reads.</summary>
    public void Publish(ClaudeState state, string? project)
    {
        var json = new StatusEvent(state, project).ToJson();
        _lastValue = NSData.FromString(json, NSStringEncoding.UTF8);

        if (_characteristic is not null)
            _manager.UpdateValue(_lastValue, _characteristic, null); // null centrals = notify all subscribers

        var glyph = state switch
        {
            ClaudeState.Busy => "🔵",
            ClaudeState.Waiting => "🟠",
            ClaudeState.Done => "🟢",
            _ => "⚪"
        };
        _onStatus($"Claude {glyph} {state}");
    }
}
