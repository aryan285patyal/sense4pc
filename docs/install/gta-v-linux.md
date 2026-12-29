# GTA V Enhanced on Linux

Use the Game Adapter in **story mode only** with BattlEye disabled (ADR 0003). It reads the player's
state and sends it to the App over localhost UDP. It runs under Proton Experimental.

## Build the Game Adapter

Install `make` and `g++-mingw-w64-x86-64` on Linux. From the repository root run

```sh
make -C src/Sense4Pc.Adapter.Gta
```

## Install in the game folder

With the game closed, open the GTA V Enhanced folder in your Steam library. In Steam, use **Manage → Browse local files**.

1. Download [Script Hook V](http://www.dev-c.com/gtav/scripthookv/) for your game version. Copy `ScriptHookV.dll`
   and `xinput1_4.dll` from its `bin` folder into the game folder. Use only this loader. Leave out `dinput8.dll`.
2. Copy `src/Sense4Pc.Adapter.Gta/bin/Sense4Pc.Adapter.Gta.asi` into the same folder.
3. In Steam, open **Properties → General → Launch options**. Keep any existing options before the following line
   and use `%command%` once.

   ```
   WINEDLLOVERRIDES="xinput1_4=n,b" %command% -nobattleye
   ```

4. Enable Steam Input under **Controller** (ADR 0005).

The App checks the per-game override in the most recently updated local Steam configuration at startup.
It warns when the override explicitly disables Steam Input and prompts you to check the setting when GTA
uses the default. If the configuration is unreadable, check **Properties → Controller** in Steam directly.

Before playing online, remove the mod files and the launch options above and re-enable BattlEye.

## Check the connection

Start the [App](linux.md) and play story mode. You can also start the App after the game. Look for `playerOnFoot`
and `equippedWeapon` in the log, then `playerInVehicle` when you get into a car and `playerOnFoot` when you get out.
The log shows changes and skips repeats. It should stay quiet during loading and in the main menu.

The App also logs `wantedLevel` when the star count changes. With the Built-in Profile the light bar
gets brighter red with each star and goes dark at zero. An existing User Profile can add the
`wanted-light` Effect and `wantedLevel` Link from the [Built-in Profile](../../src/Sense4Pc.Engine/Profiles/gta-v-enhanced.json).

Switch weapons to check the classes. Fists, grenades and the petrol can report `none`. Melee weapons report `melee`,
pistols and stun guns report `pistol`, and SMGs, rifles, machine guns and sniper rifles report `rifle`. Shotguns
report `shotgun` and heavy weapons report `heavy`.

In GTA V Enhanced 1.0.1158.16 under Proton Experimental, the player entered a car with a pistol equipped.
All 93 weapon reports during the drive still said `pistol`. The vehicle State changed on entry and exit, but
the weapon State stayed the same. A Profile that sets R2 from `equippedWeapon` alone can therefore keep the
pistol resistance on the accelerator. See the [story-mode Recording](../../tests/Sense4Pc.Engine.Tests/Recordings/gta-v-story-mode.jsonl).

If the log stays quiet, check `asiloader.log` for the plugin name and `ScriptHookV.log` for its registration and
launch. A version error means you need a compatible Script Hook V release. If the Rockstar launcher reports
“Game launch validation timed out”, stop the launch in Steam and press **Play** again.

## Capture a Recording

Press **Start recording** in the App, switch weapons, drive briefly and get out of the car. Press **Stop recording**
and find the file in `~/.local/share/sense4pc/recordings/`. The Recording includes every packet, including repeated
States. For a test fixture, copy the file into `tests/Sense4Pc.Engine.Tests/Recordings/`.
