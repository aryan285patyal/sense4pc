using Sense4Pc.Contracts;

namespace Sense4Pc.Adapter.Gta;

/// <summary>Translates GTA's weapon groups into game-agnostic weapon classes.</summary>
internal static class GtaWeaponGroups
{
    /// <summary>
    /// Fists and things without a class of their own (grenades, petrol can, fire extinguisher, parachute) are
    /// <see cref="WeaponClass.None"/>.
    /// </summary>
    public static WeaponClass ClassOf(uint groupHash) => groupHash switch
    {
        3566412244 => WeaponClass.Melee, // GROUP_MELEE
        416676503 => WeaponClass.Pistol, // GROUP_PISTOL
        690389602 => WeaponClass.Pistol, // GROUP_STUNGUN
        3337201093 => WeaponClass.Rifle, // GROUP_SMG
        970310034 => WeaponClass.Rifle, // GROUP_RIFLE
        1159398588 => WeaponClass.Rifle, // GROUP_MG
        3082541095 => WeaponClass.Rifle, // GROUP_SNIPER
        860033945 => WeaponClass.Shotgun, // GROUP_SHOTGUN
        2725924767 => WeaponClass.Heavy, // GROUP_HEAVY
        _ => WeaponClass.None,
    };
}
