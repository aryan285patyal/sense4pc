namespace Sense4Pc.Device;

/// <summary>An Effect felt in the grips. Amplitudes run 0 to 1, frequencies are in hertz.</summary>
public abstract record HapticEffect
{
    private protected HapticEffect() { }

    /// <summary>
    /// Plays once: a sine that fades in over <paramref name="Attack"/>, holds, and fades out over
    /// <paramref name="Release"/>, lasting <paramref name="Duration"/> in total.
    /// </summary>
    public sealed record Pulse(double Frequency, double Amplitude, TimeSpan Attack, TimeSpan Release, TimeSpan Duration) : HapticEffect;

    /// <summary>Plays once: recorded <paramref name="Samples"/>, 48 kHz, interleaved left grip then right grip.</summary>
    public sealed record Clip(float[] Samples, double Volume) : HapticEffect;

    /// <summary>Plays until it is replaced or stopped.</summary>
    public sealed record Continuous(double Frequency, double Amplitude) : HapticEffect;
}
