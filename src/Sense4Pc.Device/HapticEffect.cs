namespace Sense4Pc.Device;

/// <summary>
/// An Effect that plays one pulse in both grips: a sine at <paramref name="Frequency"/> hertz that
/// fades in over <paramref name="Attack"/>, holds at <paramref name="Amplitude"/> (0 to 1), and fades
/// out over <paramref name="Release"/>, lasting <paramref name="Duration"/> in total.
/// </summary>
public sealed record HapticEffect(double Frequency, double Amplitude, TimeSpan Attack, TimeSpan Release, TimeSpan Duration);
