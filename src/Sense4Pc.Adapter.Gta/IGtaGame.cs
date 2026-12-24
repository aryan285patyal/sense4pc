namespace Sense4Pc.Adapter.Gta;

/// <summary>What the adapter observes in GTA V. Read-only: a Game Adapter never changes the game.</summary>
internal interface IGtaGame
{
    /// <summary>False online, on loading screens and in menus outside the game. The rest may only be read when true.</summary>
    bool InStoryMode { get; }

    bool InVehicle { get; }

    /// <summary>GTA's name hash of the group the held weapon belongs to.</summary>
    uint WeaponGroup { get; }
}
