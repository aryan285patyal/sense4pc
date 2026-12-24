namespace Sense4Pc.Contracts;

/// <summary>State: how the vehicle the player is driving is running. Sent at a steady rate while in one.</summary>
/// <param name="Rpm">Engine speed, from 0 (not turning) to 1 (redline).</param>
public sealed record VehicleTelemetry(double Rpm) : State;
