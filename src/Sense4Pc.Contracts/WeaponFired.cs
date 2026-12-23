namespace Sense4Pc.Contracts;

/// <summary>Moment: the player's weapon just fired one shot.</summary>
public sealed record WeaponFired(WeaponClass WeaponClass) : Moment;
