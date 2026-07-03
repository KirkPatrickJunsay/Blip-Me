<div align="center">

<img src="docs/screenshots/icon.png" width="96" height="96" alt="Blip Me icon" />

# Blip Me

**Get a blip on your phone the moment your AI coding agent finishes — or needs you.**

Phone notifications for [Claude Code](https://www.anthropic.com/claude-code)'s full lifecycle — **busy · waiting · done** — delivered fully on your own network. No cloud, no accounts, no third-party push service.

![.NET MAUI](https://img.shields.io/badge/.NET%20MAUI-net10.0-512BD4)
![Platform](https://img.shields.io/badge/platform-Android-3DDC84)
![Transport](https://img.shields.io/badge/transport-MQTT%20%2B%20BLE-6366F1)
![Privacy](https://img.shields.io/badge/privacy-local--only-22C55E)

</div>

---

## What is this?

You kick off a long task in Claude Code on your Mac, walk away, and have no reliable way to know when it finishes or when it's blocked waiting for your input. **Blip Me** closes that loop: Claude Code's hooks emit a status signal on each state change, and this Android app turns it into a phone notification — even with the screen off, even off Wi-Fi (over Bluetooth).

It's built around signals you already own. Nothing leaves your LAN.

```
┌── Mac (your work machine) ───────────────────────────────────────────────┐
│  Claude Code hooks fire on each state change:                            │
│    UserPromptSubmit → busy   PermissionRequest/Notification → waiting     │
│    Stop → done                                                           │
│                                                                          │
│    ├─► mosquitto_pub  ─────────────────► MQTT broker ─┐                   │
│    └─► curl 127.0.0.1:17321 ─► Mac BLE bridge ─┐      │                   │
└────────────────────────────────────────────────┼──────┼───────────────────┘
                                          BLE ◄───┘      └───► MQTT (Wi-Fi/LAN)
                                            │                    │
                                            ▼                    ▼
┌── Android phone (Blip Me) ───────────────────────────────────────────────┐
│  Foreground service hosts both transports → ConnectionManager de-dupes    │
│  → local notification + per-state haptics/sound + live animated Home      │
└──────────────────────────────────────────────────────────────────────────┘
```

## Features

- **Full lifecycle** — distinct **Working**, **Needs you**, and **Done** signals, each independently toggleable.
- **Hybrid transport** — **MQTT** over Wi-Fi (reuses an existing broker) with a **Bluetooth LE** fallback for when the phone leaves Wi-Fi but stays in the building. Either path can be down and you're still notified; duplicates are de-duplicated.
- **Reliable when it matters** — a foreground service with a wake lock, a boot receiver, and a battery-optimization prompt keep delivery working with the screen off.
- **Smart alerts** — the time-sensitive *Needs you* state can **re-alert** (30s → 45s → 60s) until you open the app; **quiet hours** mute overnight while still letting *Needs you* through.
- **Per-state feedback** — a gentle buzz on done, an insistent triple on needs-you, an optional sound — all toggleable, independent of the (silent) system notification channels.
- **History & stats** — events grouped by day with a daily summary strip and a live elapsed timer ("working for 4m 12s").
- **A Home screen that's actually fun** — a live space scene where motion encodes state (frantic dogfight when busy, calm orbit when done). See [The Home animation](#the-home-animation).
- **Local-only & private** — no internet dependency, no telemetry, no account. See [Privacy](#privacy).

## Screenshots

| Working (busy) | Done | Notifications & alerts |
|:---:|:---:|:---:|
| ![Working](docs/screenshots/home-busy.png) | ![Done](docs/screenshots/home-done.png) | ![Settings](docs/screenshots/settings.png) |

## Architecture

| Layer | What it does |
|-------|--------------|
| **Transports** (`IStatusTransport`) | `MqttTransport` (MQTTnet) subscribes to the broker; `BleTransport` (Plugin.BLE) scans/connects to the Mac bridge and subscribes to a GATT characteristic. Both auto-reconnect. |
| **ConnectionManager** | Singleton that owns every transport, **de-duplicates** the same event arriving over more than one path, tracks the current state, and fans results out to notifications, feedback, history, escalation, and the UI. |
| **NotificationService** | Plugin.LocalNotification with three **silent** channels; the app fires its own vibration/sound so feedback is distinct and runtime-toggleable. |
| **Foreground service** | Hosts the transports for the process lifetime, holds a `PARTIAL_WAKE_LOCK`, and is restarted on boot. |
| **Shared contract** | One source of truth (`StatusEvent`, `ClaudeState`, BLE UUIDs, MQTT host/port/topic) referenced by both the app and the Mac bridge. |

## Project structure

| Path | Framework | Role |
|------|-----------|------|
| `src/BlipMe.Shared` | `netstandard2.0` | Status contract shared by app + bridge |
| `src/BlipMe.App` | `net10.0-android` | The MAUI app (MVVM, transports, notifications, animated UI) |
| `src/BlipMe.Bridge.Mac` | `net10.0-macos` | Menu-bar BLE peripheral + localhost hook listener *(code-complete; see [Roadmap](#roadmap))* |
| `tests/BlipMe.Shared.Tests` | `net10.0` | xUnit tests for the contract |
| `hooks/settings.snippet.json` | — | Claude Code hook config to merge into `~/.claude/settings.json` |

## Tech stack

.NET 10 · .NET MAUI · MVVM ([CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)) · [MQTTnet](https://github.com/dotnet/MQTTnet) · [Plugin.BLE](https://github.com/dotnet/maui-community-toolkit) · [Plugin.LocalNotification](https://github.com/thudugala/Plugin.LocalNotification) · [mosquitto](https://mosquitto.org/) broker.

## Getting started

### Prerequisites

- **.NET 10 SDK** with the MAUI workload — `dotnet workload install maui-android`
- **Android SDK** (API 26+) and a **physical Android device** (the emulator has no Bluetooth radio; MQTT works on an emulator)
- An **MQTT broker** reachable on your LAN — e.g. `brew install mosquitto` on the Mac
- **[Claude Code](https://www.anthropic.com/claude-code)** on the Mac
- `mosquitto-clients` for the `mosquitto_pub`/`mosquitto_sub` CLIs

### 1. Run a broker on your Mac

```bash
brew install mosquitto
brew services start mosquitto          # listens on 127.0.0.1:1883
```

### 2. Wire up Claude Code hooks

Merge the `hooks` block from [`hooks/settings.snippet.json`](hooks/settings.snippet.json) into `~/.claude/settings.json`. Each hook publishes a bare state string to the broker **and** pings the (optional) BLE bridge:

```jsonc
"Stop": [{ "hooks": [{ "type": "command",
  "command": "mosquitto_pub -h 127.0.0.1 -t 'claude/kirk/status' -m 'done' 2>/dev/null || true; curl -s \"http://127.0.0.1:17321/status?state=done&project=$(basename \"$PWD\")\" >/dev/null 2>&1 || true"
}]}]
```

Publishing to `127.0.0.1` keeps hooks working even if the Mac's LAN IP changes. The `curl` line fails harmlessly until the Mac BLE bridge is running.

> **Topic:** the default is `claude/kirk/status`. It's shared with an M5StickC desk gadget, so the messages are kept as bare `busy`/`waiting`/`done` strings. Change the topic in both the hooks and `src/BlipMe.Shared/StatusContract.cs` if you like.

### 3. Build & run the app

```bash
# restore + build everything
dotnet build BlipMe.slnx -c Debug

# deploy to a plugged-in Android device
dotnet build src/BlipMe.App -c Debug -f net10.0-android -t:Run
```

### 4. Point the app at your broker

On first launch a **5-step setup wizard** walks you through it. The MQTT host defaults to a LAN IP defined in `Protocol.DefaultMqttHost` (`src/BlipMe.Shared/StatusContract.cs`) — set it to **your Mac's LAN IP** there, or edit it anytime in the app's **Connection** tab. Then grant notifications and "Allow background activity" when prompted.

## Verify end-to-end

With the app running and connected (Home shows **MQTT · Connected**):

```bash
mosquitto_pub -h 127.0.0.1 -t claude/kirk/status -m busy      # → "Working…"
mosquitto_pub -h 127.0.0.1 -t claude/kirk/status -m waiting   # → "Needs you"
mosquitto_pub -h 127.0.0.1 -t claude/kirk/status -m done      # → "Done"
```

Then run a real Claude Code task and confirm the phone goes **busy → done**, and shows **waiting** on a permission prompt.

```bash
# unit tests for the contract
dotnet test tests/BlipMe.Shared.Tests
```

## Reliability (Android background delivery)

Android aggressively throttles background apps. Blip Me mitigates this, but two levers matter most:

- **Allow background activity** — Settings → *Reliability* requests the battery-optimization exemption. This is the single biggest factor in prompt screen-off delivery.
- **Keep the foreground service alive** — it holds a wake lock and is restarted on boot; don't force-stop the app.

MQTT delivery can lag by tens of seconds while backgrounded on a restricted device; the BLE path is the intended low-latency channel for that case.

## The Home animation

The Home screen is a live space scene where **motion intensity encodes state** — busy is frantic, done is calm:

| State | Scene |
|-------|-------|
| **Working** | Blue ship, animated exhaust, streaking stars, an intermittent **dogfight** (dodge/shield/damage/explosion), meteor fly-bys |
| **Needs you** | Orange ship drifting slowly, a pulsing `!` beacon + expanding radar ping |
| **Done** | Green ship over a **planet** with a defense turret, engine off, stars nearly still |
| **Idle** | Ship floating gently, near-still stars |

An ambient scheduler keeps it from ever repeating identically — cameos (shooting stars, a UFO saucer, asteroids, collectible power-ups, a wingman squadron, a rare ship upgrade), randomized dogfights, and an occasional **boss saucer** with a health bar. Built from [Kenney](https://kenney.nl) CC0 art; all animation is plain MAUI `TranslateTo`/`ScaleTo`/`FadeTo` loops in `Views/HomePage.xaml.cs`.

## Roadmap

- [x] MQTT path + notifications + foreground service
- [x] BLE central in the app (hybrid transport)
- [x] Resilience — wake lock, boot receiver, battery-optimization prompt
- [x] History, stats, per-state feedback, escalation, quiet hours
- [ ] **Mac BLE bridge build** — `src/BlipMe.Bridge.Mac` is code-complete (menu-bar `CBPeripheralManager` + `HttpListener`) but not yet built; it needs Xcode 26.5 and `sudo dotnet workload install macos`. It's kept out of `BlipMe.slnx` until buildable.
- [ ] Theme / clean view
- [ ] Multi-session dashboard
- [ ] Home-screen widget
- [ ] iOS

## Privacy

Blip Me is **local-only by design**. It has no backend, no analytics, and no account. Status flows over your own MQTT broker and/or a direct Bluetooth link between your Mac and phone — nothing is sent to the internet. The only data the app stores is a local, on-device history of state changes.

## Credits

- **Art:** [Kenney](https://kenney.nl) — CC0 / public domain: *Space Shooter Remastered*, *Emotes Pack*, *Planets*. Tab glyphs are Material-style monochrome SVGs.
- **Libraries:** MQTTnet, Plugin.BLE, Plugin.LocalNotification, CommunityToolkit.Mvvm.

## License

Application code is released under the [MIT License](LICENSE). The bundled [Kenney](https://kenney.nl) art is CC0 (public domain).

---

<div align="center">
<sub>Blip Me is an independent project and is not affiliated with or endorsed by Anthropic. "Claude" and "Claude Code" are referenced only to describe interoperability.</sub>
</div>
