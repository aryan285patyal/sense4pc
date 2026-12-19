# Installing on Linux

## Controller access (udev rule)

sense-4-pc writes trigger Effects to the DualSense through its `/dev/hidraw*` node. By default only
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

Needs the .NET 10 SDK.

```sh
dotnet test                              # the test suite; no controller needed
dotnet run --project src/Sense4Pc.App    # the tray App; listens on 127.0.0.1:49650
```

## Sending a test Game Event

With the App running and a DualSense plugged in over USB:

```sh
dotnet run --project tools/Sense4Pc.SendEvent -- pistol   # right trigger: gun click
dotnet run --project tools/Sense4Pc.SendEvent -- rifle    # right trigger: steady resistance
dotnet run --project tools/Sense4Pc.SendEvent -- none     # right trigger: released
dotnet run --project tools/Sense4Pc.SendEvent -- --raw '{"schemaVersion":2}'   # rejected, shows in the log
```

Any UDP client works too, e.g.
`echo -n '{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}' | nc -u -w0 127.0.0.1 49650`.
