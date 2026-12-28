<p align="center">
  <img src="docs/media/banner.svg" alt="sense-4-pc: adaptive triggers and HD haptics for PC games that don't have them" width="100%">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/status-early%20development-ff9d5c" alt="Status: early development">
  <img src="https://img.shields.io/badge/platform-Linux-4aa8ff" alt="Platform: Linux">
  <img src="https://img.shields.io/badge/.NET-10-512bd4" alt=".NET 10">
  <a href="https://github.com/aryan285patyal/sense4pc/issues"><img src="https://img.shields.io/github/issues/aryan285patyal/sense4pc" alt="Open issues"></a>
  <a href="https://github.com/aryan285patyal/sense4pc/issues?q=is%3Aissue+is%3Aclosed"><img src="https://img.shields.io/github/issues-closed/aryan285patyal/sense4pc" alt="Closed issues"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green" alt="License: MIT"></a>
</p>

sense-4-pc makes a PS5 DualSense controller react to PC games that don't fully support it. A pistol's trigger clicks, a shotgun's pulls heavy, and each shot is felt in the grips. Games are added one at a time, starting with **GTA V Enhanced** story mode.

> [!IMPORTANT]
> **GTA V Enhanced support is experimental.** The Game Adapter reports player and weapon States in story mode. Shot and driving Effects are still in development.

## What it does

<p align="center">
  <img src="docs/media/effects.gif" alt="Animation: for a pistol, a rifle and a shotgun in turn, a Game Event arrives, the right trigger gets that weapon's resistance, and firing plays a pulse in the grips" width="880">
</p>

<p align="center"><sub>Drawn from the settings the app uses today. An illustration, not a recording of the controller.</sub></p>

## Where it stands

*Last updated 28 December 2026.*

### ✅ Working

Checked by hand on a USB DualSense, except the shotgun's trigger setting.

| Feature | What works |
|---|---|
| **Adaptive triggers** | The right trigger changes with the equipped weapon: pistol, rifle or shotgun |
| **HD haptics** | Each shot plays a pulse in the grips, different for each weapon, while the controller's headset jack keeps working |
| **Profiles** | Change how the game feels by editing a file. Saving applies it at once, and a mistake keeps the last working version. [Guide](docs/profiles.md) |
| **Reconnecting** | Unplug the controller and plug it back in, and haptics recover on their own |
| **Bad input** | Broken or unknown events are logged and ignored |

**Recordings** work too: save a stream of game events and replay it without the game. Automated tests cover this.

### 🚧 In progress

| Feature | State |
|---|---|
| **[GTA V adapter](docs/install/gta-v-linux.md)** ([#43](https://github.com/aryan285patyal/sense4pc/issues/43)) | Reports your weapon and whether you're on foot or in a vehicle. The player States have been tested in story mode under Proton Experimental. |

### ❌ Not working yet

| Limit | Details |
|---|---|
| **Haptics are slower than planned** | The goal was 30 ms. The median is 80 ms, or 56 ms in exclusive mode. About 50 ms of that appears to be the controller itself, so the goal is probably out of reach. [Measurements](docs/install/linux.md#latency) |
| **One haptic effect at a time** | A new one cuts off the one before it ([#6](https://github.com/aryan285patyal/sense4pc/issues/6)) |
| **GTA's own rumble mutes our haptics** | Turning vibration off in the game or in Steam Input is the first fix to try ([ADR 0005](docs/adr/0005-trigger-arbitration-decided-by-spike.md)) |
| **Left trigger** | The built-in Profile doesn't use it yet |
| **Bluetooth and Windows** | Only USB on Linux is supported |
| **Installer** | There are no releases, so you build it from source |

## The app

<p align="center">
  <img src="docs/media/app.gif" alt="The sense-4-pc window: game events arrive in a live log, a bad packet is rejected, then a Recording is replayed" width="760">
</p>

<p align="center"><sub>The real app window, receiving test events and then replaying a Recording. The controller is simulated here.</sub></p>

## What's next

| Upgrade | What you'll get |
|---|---|
| **Layered effects** ([#6](https://github.com/aryan285patyal/sense4pc/issues/6)) | Feel a gunshot over a running engine, without distortion |
| **GTA on foot** ([#8](https://github.com/aryan285patyal/sense4pc/issues/8)) | Feel shots, damage, nearby explosions and hard landings |
| **GTA weapon triggers** ([#9](https://github.com/aryan285patyal/sense4pc/issues/9)) | A distinct trigger for every weapon class, and the wanted level back on the light bar |
| **GTA driving** ([#10](https://github.com/aryan285patyal/sense4pc/issues/10)) | An engine you feel through the grips, pedals that push back, and collisions |
| **Trigger editor** ([#11](https://github.com/aryan285patyal/sense4pc/issues/11)) | Adjust how a trigger feels in the app, with the controller in your hands |
| **Windows** | The same app on Windows, after Linux ([ADR 0006](docs/adr/0006-linux-first-device-layer-per-os.md)) |

## Try it

You need Linux, a DualSense on a USB cable, and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
git clone https://github.com/aryan285patyal/sense4pc.git
cd sense4pc
dotnet run --project src/Sense4Pc.App
```

If the app says it can't open the controller, [install the udev rule](docs/install/linux.md#controller-access-udev-rule).

With the app running, send it events from a second terminal in the same folder:

```sh
dotnet run --project tools/Sense4Pc.SendEvent -- pistol        # the right trigger clicks
dotnet run --project tools/Sense4Pc.SendEvent -- fire shotgun  # a pulse in the grips
dotnet run --project tools/Sense4Pc.SendEvent -- none          # the trigger is loose again
```

The [Linux guide](docs/install/linux.md) covers the tray icon, haptic modes and Recordings.

## How it works

```mermaid
flowchart LR
    G["GTA V<br/>story mode"] -.-> A["Game Adapter<br/>(in progress)"]
    A -. "Game Events<br/>JSON over local UDP" .-> E["Engine"]
    T["Test tool"] -- "Game Events" --> E
    R["Recording"] -- "replay" --> E
    P["Profile"] --> E
    E --> TR["Triggers"]
    E --> H["Grip haptics"]
```

Solid lines work today; dotted lines are in progress. The adapter only reports what happened in the game, and the Profile decides how it feels.

- **It doesn't take over your controller.** The game and Steam read it as usual. sense-4-pc reads how far you pull L2 and R2 and sends effects to the controller ([ADR 0001](docs/adr/0001-overlay-not-exclusive-controller-owner.md)).
- **It stays out of online play.** Adapters never run in a session protected by anti-cheat, so GTA support is for story mode only ([ADR 0003](docs/adr/0003-no-adapters-in-anti-cheat-sessions.md)).

## Development

```sh
dotnet test   # no controller needed
```

Coding with an AI agent? Codex and Claude Code both work, from the same rules in [AGENTS.md](AGENTS.md). See the [setup](docs/agents/setup.md).

Start with the [glossary](CONTEXT.md), the [design decisions](docs/adr) and the [open issues](https://github.com/aryan285patyal/sense4pc/issues).

## License

[MIT](LICENSE). Not affiliated with Sony or Rockstar Games.
