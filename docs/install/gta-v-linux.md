# GTA V Enhanced on Linux

Use the Game Adapter in **story mode only** with BattlEye disabled (ADR 0003). The plugin reads the player's
state and sends it to the App over localhost UDP. It runs under Proton Experimental.

## Build the plugin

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

Before playing online, remove the mod files and the launch options above and re-enable BattlEye.

## Check the connection

Start the [App](linux.md) and play story mode. For the first test build, look for `playerOnFoot` in the App's log,
then `playerInVehicle` when you get into a car and `playerOnFoot` when you get out. The log should stay quiet
during loading and in the main menu. You can start the App after the game.

If the log stays quiet, check `asiloader.log` for the plugin name and `ScriptHookV.log` for its registration and
launch. A version error means you need a compatible Script Hook V release. If the Rockstar launcher reports
“Game launch validation timed out”, stop the launch in Steam and press **Play** again.
