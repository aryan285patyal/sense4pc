namespace Sense4Pc.Contracts;

/// <summary>State: the player is in a vehicle, driving or not. It and <see cref="PlayerOnFoot"/> replace each other.</summary>
public sealed record PlayerInVehicle : State;
