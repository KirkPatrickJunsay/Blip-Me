using AppKit;
using BlipMe.Shared;
using Foundation;

namespace BlipMe.Bridge.Mac;

/// <summary>
/// Menu-bar agent. On launch it starts the BLE peripheral (advertises the status service) and the
/// localhost HTTP listener that Claude's hooks curl into. The status-bar title reflects the last
/// event and the BLE state so you can see it working at a glance.
/// </summary>
[Register("AppDelegate")]
public sealed class AppDelegate : NSApplicationDelegate
{
    private NSStatusItem? _statusItem;
    private BlePeripheral? _ble;
    private HookListener? _listener;

    public override void DidFinishLaunching(NSNotification notification)
    {
        _statusItem = NSStatusBar.SystemStatusBar.CreateStatusItem(NSStatusItemLength.Variable);
        if (_statusItem.Button is not null)
            _statusItem.Button.Title = "Claude ⚪";

        var menu = new NSMenu();
        menu.AddItem(new NSMenuItem($"Bridge port: {Protocol.BridgeHttpPort}") { Enabled = false });
        menu.AddItem(NSMenuItem.SeparatorItem);
        menu.AddItem(new NSMenuItem("Quit", (_, _) => NSApplication.SharedApplication.Terminate(this)));
        _statusItem.Menu = menu;

        _ble = new BlePeripheral(SetTitle);
        _listener = new HookListener(Protocol.BridgeHttpPort, (state, project) => _ble.Publish(state, project));
        _listener.Start();
    }

    public override void WillTerminate(NSNotification notification)
    {
        _listener?.Stop();
    }

    private void SetTitle(string text) =>
        NSApplication.SharedApplication.InvokeOnMainThread(() =>
        {
            if (_statusItem?.Button is not null)
                _statusItem.Button.Title = text;
        });
}
