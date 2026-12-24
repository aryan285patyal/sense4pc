namespace Sense4Pc.Contracts;

/// <summary>The class of weapon the player currently holds, in game-agnostic terms.</summary>
public enum WeaponClass
{
    None,
    Melee,
    Pistol,
    Rifle,
    Shotgun,

    /// <summary>Launchers, miniguns and the like.</summary>
    Heavy,
}

/// <summary>State: the weapon the player is holding right now.</summary>
public sealed record EquippedWeapon(WeaponClass WeaponClass) : State;
