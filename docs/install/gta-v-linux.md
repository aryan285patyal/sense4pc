# GTA V Enhanced on Linux

How to install the Game Adapter that tells sense-4-pc what happens in GTA V. It works in **story mode only**: it goes
quiet online, and mods don't run with BattlEye on (ADR 0003).

> **Not yet walked through in the real game.** These steps come from the
> [Script Hook V .NET Enhanced discussion on Linux](https://github.com/Chiheb-Bacha/ScriptHookVDotNetEnhanced/discussions/17).
> What has been checked is that the built adapter loads under Proton against Script Hook V .NET Enhanced 1.1.0.6 and that
> its packets reach the App. Remove this note once someone has played with it.

Two paths are used below. Change them if your Steam library is elsewhere; `3240220` is GTA V Enhanced's Steam ID.

```sh
GAME="$HOME/.local/share/Steam/steamapps/common/Grand Theft Auto V Enhanced"
PREFIX="$HOME/.local/share/Steam/steamapps/compatdata/3240220"
```

## 1. GE-Proton

Unpack a [GE-Proton release](https://github.com/GloriousEggroll/proton-ge-custom/releases) into
`~/.local/share/Steam/compatibilitytools.d/` and restart Steam. In the game's **Properties → Compatibility**, force
that version. Start the game once up to the main menu so the Rockstar launcher gets installed, then quit.

## 2. .NET Framework 4.8 and the Visual C++ runtime

The .NET that comes with Proton (Wine Mono) isn't enough: Script Hook V .NET crashes on it. Changing the prefix can break
it, so back it up first. It may hold your story saves.

```sh
cp -a "$PREFIX" "$PREFIX.backup"
protontricks 3240220 vcrun2022
protontricks 3240220 dotnet48
protontricks 3240220 win10          # the .NET installer leaves the prefix set to an old Windows version
```

People report that `dotnet48` fails under Proton with `Failed to extract cabinet: "netfx_core.mzz"`. If it does, restore
the backup, close Steam and protontricks, and install it with your distribution's own Wine and winetricks instead:

```sh
export WINEPREFIX="$PREFIX/pfx"
winetricks -q dotnet48
winetricks win10
wineserver -w
unset WINEPREFIX
```

## 3. Script Hook V and Script Hook V .NET Enhanced

Both have to support your exact game version, so they can stop working after a game update until they are updated too.

1. [Script Hook V](http://www.dev-c.com/gtav/scripthookv/): copy `ScriptHookV.dll` and the loader `xinput1_4.dll` from its
   `bin` folder to `$GAME`.
2. [Script Hook V .NET Enhanced](https://github.com/Chiheb-Bacha/ScriptHookVDotNetEnhanced/releases) (SHVDNE): copy
   `ScriptHookVDotNet.asi`, `ScriptHookVDotNet2.dll`, `ScriptHookVDotNet3.dll`, `MinHook.x64.dll` and
   `ScriptHookVDotNet.ini` to `$GAME`.

## 4. The Game Adapter

From this repository:

```sh
dotnet build -c Release src/Sense4Pc.Adapter.Gta
mkdir -p "$GAME/scripts/sense4pc"
cp src/Sense4Pc.Adapter.Gta/bin/Release/net48/*.dll "$GAME/scripts/sense4pc/"
```

That is two files: `Sense4Pc.Adapter.Gta.dll` and `Sense4Pc.Contracts.dll`.

## 5. Steam settings

In the game's **Properties**:

- **General → Launch options**: load Script Hook V, and turn BattlEye off.

  ```
  PROTON_USE_XALIA=0 WINEDLLOVERRIDES="xinput1_4=n,b" %command% -nobattleye
  ```

  `PROTON_USE_XALIA=0` turns off a Proton helper that is reported to crash once the real .NET is installed.
- **Controller**: enable Steam Input (ADR 0005).

GTA Online needs BattlEye. To play it, remove the launch options and move the mod files out of the game folder.

## 6. Check it

Start sense-4-pc, then GTA V story mode. Once your character is in the world, the App's log shows
`playerOnFoot` and `equippedWeapon`, and a new line whenever you get in or out of a vehicle or switch weapons.
Repeats aren't logged. Starting or quitting the App while you play is fine.

| Nothing in the log? | |
|---|---|
| `asiloader.log` missing in `$GAME` | The loader didn't start: check the launch options. |
| It says `"ScriptHookVDotNet.asi" failed to load` | .NET Framework 4.8 or the Visual C++ runtime is missing. |
| Script Hook V shows a "critical error" about the game version | It doesn't support your game version yet. |
| `ScriptHookVDotNet.log` doesn't mention `Sense4Pc.Adapter.Gta.dll` | The files aren't in `$GAME/scripts`. |

## Capturing a Recording for tests

Press **Start recording** in the App, play for a minute or two (on foot, each weapon class, in and out of a car), then
press **Stop recording**. Copy the file from `~/.local/share/sense4pc/recordings/` to
`tests/Sense4Pc.Engine.Tests/Recordings/`.
