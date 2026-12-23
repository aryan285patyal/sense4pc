using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>
/// Renders the current haptic Effect as samples. One Effect plays at a time: a new one replaces the
/// one playing, until mixing exists (#6).
/// </summary>
internal sealed class HapticPlayer(TimeProvider time)
{
    /// <summary>A Moment is only worth feeling now: if the output goes quiet for longer than this, drop the Effect.</summary>
    private static readonly TimeSpan MaxGap = TimeSpan.FromMilliseconds(100);

    private readonly Lock _lock = new();
    private HapticEffect? _effect;
    private int _position;
    private long _lastActive;

    public void Play(HapticEffect effect)
    {
        lock (_lock)
            (_effect, _position, _lastActive) = (effect, 0, time.GetTimestamp());
    }

    public void Render(Span<float> samples)
    {
        samples.Clear();
        lock (_lock)
        {
            if (time.GetElapsedTime(_lastActive) > MaxGap)
                _effect = null;
            _lastActive = time.GetTimestamp();

            for (var i = 0; i < samples.Length && _effect is not null; i += 2)
            {
                var seconds = (double)_position++ / IHapticOutput.SampleRate;
                if (seconds >= _effect.Duration.TotalSeconds)
                {
                    _effect = null;
                    break;
                }
                samples[i] = samples[i + 1] = (float)SampleAt(_effect, seconds);
            }
        }
    }

    private static double SampleAt(HapticEffect effect, double seconds)
    {
        var fadeIn = effect.Attack > TimeSpan.Zero ? seconds / effect.Attack.TotalSeconds : 1;
        var fadeOut = effect.Release > TimeSpan.Zero
            ? (effect.Duration.TotalSeconds - seconds) / effect.Release.TotalSeconds
            : 1;
        var envelope = Math.Min(1, Math.Min(fadeIn, fadeOut));
        return effect.Amplitude * envelope * Math.Sin(2 * Math.PI * effect.Frequency * seconds);
    }
}
