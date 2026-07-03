using AppKit;

namespace BlipMe.Bridge.Mac;

internal static class Program
{
    private static void Main(string[] args)
    {
        NSApplication.Init();
        var app = NSApplication.SharedApplication;
        // Accessory = menu-bar agent, no Dock icon.
        app.ActivationPolicy = NSApplicationActivationPolicy.Accessory;
        app.Delegate = new AppDelegate();
        app.Run();
    }
}
