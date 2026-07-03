using BlipMe.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BlipMe.App.ViewModels;

/// <summary>MQTT broker configuration. BLE pairing UI is added in Phase 3.</summary>
public partial class SetupViewModel : ObservableObject
{
    private readonly ISettingsService _settings;

    [ObservableProperty] private string _mqttHost;
    [ObservableProperty] private string _mqttPort;
    [ObservableProperty] private string _mqttTopic;
    [ObservableProperty] private string _savedMessage = string.Empty;

    public SetupViewModel(ISettingsService settings)
    {
        _settings = settings;
        _mqttHost = settings.MqttHost;
        _mqttPort = settings.MqttPort.ToString();
        _mqttTopic = settings.MqttTopic;
    }

    [RelayCommand]
    private void Save()
    {
        _settings.MqttHost = MqttHost.Trim();
        if (int.TryParse(MqttPort, out var port))
            _settings.MqttPort = port;
        _settings.MqttTopic = MqttTopic.Trim();
        SavedMessage = "Saved. Restart the app to reconnect with new settings.";
    }
}
