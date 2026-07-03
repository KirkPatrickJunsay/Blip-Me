using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlipMe.Shared
{
    /// <summary>
    /// The lifecycle states Claude Code reports through its hooks.
    /// Busy    = a task started (UserPromptSubmit).
    /// Waiting = Claude is blocked on the user (PermissionRequest / Notification / Elicitation).
    /// Done    = the turn finished (Stop).
    /// </summary>
    public enum ClaudeState
    {
        Busy,
        Waiting,
        Done
    }

    /// <summary>
    /// A single status update. Serialized as JSON over BLE (the Mac companion stamps
    /// <see cref="TimestampUtc"/> and <see cref="Project"/>). Over MQTT the payload is a
    /// bare state string (e.g. "busy") to stay compatible with the existing M5StickC, so the
    /// phone stamps arrival time itself — see <see cref="TryParseState"/>.
    /// </summary>
    public sealed class StatusEvent
    {
        [JsonPropertyName("state")]
        public ClaudeState State { get; set; }

        [JsonPropertyName("project")]
        public string? Project { get; set; }

        [JsonPropertyName("ts")]
        public DateTimeOffset TimestampUtc { get; set; }

        /// <summary>Local short-time label for display (not serialized).</summary>
        [JsonIgnore]
        public string TimeLabel => TimestampUtc.ToLocalTime().ToString("t");

        public StatusEvent() { }

        public StatusEvent(ClaudeState state, string? project = null, DateTimeOffset? timestampUtc = null)
        {
            State = state;
            Project = project;
            TimestampUtc = timestampUtc ?? DateTimeOffset.UtcNow;
        }

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

        public static StatusEvent? FromJson(string json)
        {
            try { return JsonSerializer.Deserialize<StatusEvent>(json, JsonOptions); }
            catch (JsonException) { return null; }
        }

        /// <summary>
        /// Parse a bare MQTT/plain payload such as "busy" / "waiting" / "done"
        /// (case-insensitive, trimmed). Returns false for anything unrecognized.
        /// </summary>
        public static bool TryParseState(string? raw, out ClaudeState state)
        {
            state = ClaudeState.Done;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            switch (raw!.Trim().ToLowerInvariant())
            {
                case "busy": state = ClaudeState.Busy; return true;
                case "waiting": state = ClaudeState.Waiting; return true;
                case "done": state = ClaudeState.Done; return true;
                default: return false;
            }
        }
    }

    /// <summary>
    /// Fixed identifiers shared by the phone app and the Mac companion. Changing a UUID
    /// requires re-pairing, so these are frozen.
    /// </summary>
    public static class Protocol
    {
        // BLE GATT service + status characteristic (custom 128-bit UUIDs).
        public const string BleServiceUuid = "6b1d0001-4d7a-4b2c-9c3e-8f2a1e5c0a11";
        public const string BleStatusCharacteristicUuid = "6b1d0002-4d7a-4b2c-9c3e-8f2a1e5c0a11";

        // Localhost bridge that Claude hooks curl into on the Mac.
        public const int BridgeHttpPort = 17321;

        // MQTT broker = mosquitto on the Mac. This is the Mac's current LAN IP; if it changes
        // (DHCP), update it in the app's Connection tab. A DHCP reservation keeps it stable.
        // (The Mac's own hooks publish to 127.0.0.1, which is immune to IP changes.)
        public const string DefaultMqttHost = "192.168.100.109";
        public const int DefaultMqttPort = 1883;
        public const string DefaultMqttTopic = "claude/kirk/status";
    }
}
