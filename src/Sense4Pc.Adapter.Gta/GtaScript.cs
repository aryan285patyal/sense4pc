using System.Diagnostics;
using GTA;
using GTA.Native;

namespace Sense4Pc.Adapter.Gta;

/// <summary>The Game Adapter for GTA V story mode. Script Hook V .NET finds this class, creates it and ticks it every frame.</summary>
public sealed class GtaScript : Script
{
    public GtaScript()
    {
        var sender = new GameEventSender();
        var reporter = new StateReporter(new GtaGame(), sender.Send);
        var clock = Stopwatch.StartNew();
        Tick += (_, _) => reporter.Tick(clock.Elapsed);
        Aborted += (_, _) => sender.Dispose();
    }

    private sealed class GtaGame : IGtaGame
    {
        public bool InStoryMode =>
            !Function.Call<bool>(Hash.NETWORK_IS_GAME_IN_PROGRESS)
            && !Function.Call<bool>(Hash.NETWORK_IS_IN_SESSION)
            && !Function.Call<bool>(Hash.NETWORK_IS_SESSION_ACTIVE)
            && !Game.IsLoading
            && Game.Player.Character.Exists();

        public bool InVehicle => Game.Player.Character.IsInVehicle();

        public uint WeaponGroup => (uint)Game.Player.Character.Weapons.Current.Group;
    }
}
