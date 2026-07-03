namespace BlipMe.App.Services;

/// <summary>
/// Whether the app is exempt from Doze/battery optimization — the single biggest lever for reliable
/// screen-off notification delivery. No-op / always-true on platforms without the concept.
/// </summary>
public interface IBatteryOptimization
{
    bool IsIgnoringBatteryOptimizations();
    void RequestExemption();
}

/// <summary>Fallback used when no platform implementation is registered.</summary>
public sealed class NoopBatteryOptimization : IBatteryOptimization
{
    public bool IsIgnoringBatteryOptimizations() => true;
    public void RequestExemption() { }
}
