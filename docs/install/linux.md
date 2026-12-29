# Installing on Linux

## Controller access (udev rule)

sense-4-pc reads trigger positions and writes trigger Effects through the DualSense `/dev/hidraw*` node. By default only
root can open that node. The udev rule in [`packaging/linux/70-sense4pc-dualsense.rules`](../../packaging/linux/70-sense4pc-dualsense.rules)
tags USB DualSense and DualSense Edge controllers with `uaccess`, so whoever is logged in at the
seat gets read/write access, with no extra group or root needed.

```sh
sudo cp packaging/linux/70-sense4pc-dualsense.rules /etc/udev/rules.d/
sudo udevadm control --reload-rules
sudo udevadm trigger --subsystem-match=hidraw
```

Then unplug and replug the controller. To check:

```sh
for d in /sys/class/hidraw/hidraw*; do grep -q 054C:00000CE6 $d/device/uevent && getfacl -p /dev/$(basename $d); done
```

Your user should appear with `rw-`. If Steam is installed, its own `60-steam-input.rules` may already
grant this; the rule above is harmless alongside it.

The rule file must sort before `73-seat-late.rules` (which applies `uaccess`), hence the `70-` prefix.

## Tray icon

The App lives in the system tray (StatusNotifierItem over D-Bus). KDE Plasma and most other desktops
show it out of the box. On stock GNOME, install and enable the **AppIndicator and KStatusNotifierItem
Support** extension (`gnome-shell-extension-appindicator` on Ubuntu). Otherwise there is no tray icon,
and closing the window leaves the App running hidden. In that case, stop it with `pkill -f sense4pc`.

## Building and running

Needs the .NET 10 SDK. The GTA packet tests also need `g++`.

```sh
dotnet test                              # the test suite; no controller needed
dotnet run --project src/Sense4Pc.App    # the tray App; listens on 127.0.0.1:49650
```

For GTA V, see [GTA V on Linux](gta-v-linux.md).

## Changing how a game feels

Choose a game to see its Links. Select a Link to see its Effects, or click a trigger or Grip to
filter the list. Click the same part again to show all Links. To edit the JSON, follow the
[Profile guide](../profiles.md).

## Haptics

The controller's grips are driven as sound, on channels 3 and 4 of its USB audio device. There are two modes,
switched with the **Exclusive haptics** checkbox under **Controller settings** (saved in `~/.config/sense-4-pc/settings.json`):

- **Shared (default)** goes through PipeWire. The controller's speaker and headset jack keep working. It needs the
  controller's normal audio profile ("HiFi"), not "Pro Audio", because it uses the hidden four-channel sink
  `alsa_output.hw_Controller_0` that PipeWire only creates there (seen with PipeWire 1.6.2 and WirePlumber 0.5.13).
- **Exclusive** opens the ALSA device directly. It is about 24 ms faster, but nothing else can use the controller's
  speaker or headset jack. After switching, it can take a few seconds for PipeWire to let go of the device.

### Latency

Measured from sending the Game Event to the controller's own accelerometer feeling the buzz (2026-12-23, USB, 50 shots
each). The target in #3 was 30 ms:

| mode | median | 95th percentile |
|---|---|---|
| shared | 80 ms (30 shots) | 84 ms |
| exclusive | 56 ms | 60 ms |

**Neither mode meets the target, and it's probably out of reach for software.** About 50 ms of it appears to be the
controller itself. In one-off tests (not in this repo), a plain HID rumble command with no audio involved also took 56 ms,
and writing audio straight to the device without the App gave the same delay. The sensor isn't late (tapping a button shows up as
movement within 0-8 ms). Our own share is roughly 28 ms shared and 8 ms exclusive.

Shared mode was 72 ms with blocks half the size, but .NET's garbage collector pauses then made blocks late, felt as steps
in a continuous Effect. Exclusive mode keeps its small
blocks for low latency: with an engine running it had 3 dropouts in the first 15 seconds after start, then none.

To measure again, start the App, lay the controller still on something soft and run
`dotnet run --project tools/Sense4Pc.MeasureLatency`.

## Sending a test Game Event

With the App running and a DualSense plugged in over USB:

```sh
dotnet run --project tools/Sense4Pc.SendEvent -- pistol   # right trigger: gun click
dotnet run --project tools/Sense4Pc.SendEvent -- rifle    # right trigger: hard point, then ticks when pulled past it
dotnet run --project tools/Sense4Pc.SendEvent -- none     # right trigger: released
dotnet run --project tools/Sense4Pc.SendEvent -- fire pistol    # grips: one short pulse (also: rifle, shotgun)
dotnet run --project tools/Sense4Pc.SendEvent -- --raw '{"schemaVersion":2}'   # rejected, shows in the log
```

Any UDP client works too, e.g.
`echo -n '{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}' | nc -u -w0 127.0.0.1 49650`.

## Recording and replaying Game Events

**Start recording** under **Game Events** captures every incoming Game Event, with its timing, until you
press **Stop recording**. Recordings are saved to `~/.local/share/sense4pc/recordings/`.

**Test with a Recording** plays one back through the Engine to the controller, no game needed. Use
**Stop replay** to stop it early. While it
replays, live Game Events still show in the log (and are captured if you're recording) but don't reach
the controller.

A Recording is a JSON Lines file: a header with the Game Event schema version, then one Game Event per
line. The App refuses one made with a different schema version. To turn one into a regression test, copy it to
`tests/Sense4Pc.Engine.Tests/Recordings/` and replay it as `RecordingTests` does.
