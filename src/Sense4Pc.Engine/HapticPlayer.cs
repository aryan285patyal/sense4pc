using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>
/// Renders the current haptic Effects as samples: at most one that plays once and one continuous. A new
/// one replaces the one of its kind, and the continuous one goes quiet while the other plays, until
/// mixing exists (#6).
/// </summary>
internal sealed class HapticPlayer(TimeProvider time)
{
    /// <summary>A Moment is only worth feeling now: if the output goes quiet for longer than this, drop its Effect.</summary>
    private static readonly TimeSpan MaxGap = TimeSpan.FromMilliseconds(100);

    /// <summary>States are sent repeatedly. If one stops coming for this long (the game quit or crashed), so does its Effect.</summary>
    private static readonly TimeSpan MaxStateAge = TimeSpan.FromMilliseconds(500);

    /// <summary>How far a continuous Effect moves to its new values in one sample: about 5 ms to settle, so changes don't click.</summary>
    private const double Glide = 1 / (0.005 * IHapticOutput.SampleRate);

    private readonly Lock _lock = new();
    private HapticEffect? _once;
    private int _position;
    private long _lastActive;
    private HapticEffect.Continuous? _continuous;
    private long _lastState;
    private double _phase, _frequency, _amplitude;

    /// <summary>Plays a pulse or a clip from its start.</summary>
    public void Play(HapticEffect effect)
    {
        lock (_lock)
            (_once, _position, _lastActive) = (effect, 0, time.GetTimestamp());
    }

    /// <summary>Plays <paramref name="effect"/> from now on, or stops with null. Call again for every State received.</summary>
    public void SetContinuous(HapticEffect.Continuous? effect)
    {
        lock (_lock)
            (_continuous, _lastState) = (effect, time.GetTimestamp());
    }

    public void Render(Span<float> samples)
    {
        lock (_lock)
        {
            if (time.GetElapsedTime(_lastActive) > MaxGap)
                _once = null;
            _lastActive = time.GetTimestamp();
            if (time.GetElapsedTime(_lastState) > MaxStateAge)
                _continuous = null;

            for (var i = 0; i < samples.Length; i += 2)
            {
                var (left, right) = NextOnce();
                var under = NextContinuous();
                samples[i] = (float)Math.Clamp(left + under, -1, 1);
                samples[i + 1] = (float)Math.Clamp(right + under, -1, 1);
            }
        }
    }

    private (double Left, double Right) NextOnce()
    {
        var position = _position++;
        switch (_once)
        {
            case HapticEffect.Pulse pulse when (double)position / IHapticOutput.SampleRate is var seconds && seconds < pulse.Duration.TotalSeconds:
                var sample = SampleAt(pulse, seconds);
                return (sample, sample);
            case HapticEffect.Clip clip when 2 * position + 1 < clip.Samples.Length:
                return (clip.Volume * clip.Samples[2 * position], clip.Volume * clip.Samples[2 * position + 1]);
            default:
                _once = null;
                return (0, 0);
        }
    }

    private double NextContinuous()
    {
        var target = _once is null && _continuous is not null ? _continuous.Amplitude : 0;
        if (_continuous is not null)
            _frequency = _amplitude == 0 ? _continuous.Frequency : _frequency + Glide * (_continuous.Frequency - _frequency);
        _amplitude += Glide * (target - _amplitude);
        if (target == 0 && _amplitude < 0.0001)
            _amplitude = _phase = 0;
        if (_amplitude == 0)
            return 0;
        _phase = (_phase + _frequency / IHapticOutput.SampleRate) % 1;
        return _amplitude * Math.Sin(2 * Math.PI * _phase);
    }

    private static double SampleAt(HapticEffect.Pulse effect, double seconds)
    {
        var fadeIn = effect.Attack > TimeSpan.Zero ? seconds / effect.Attack.TotalSeconds : 1;
        var fadeOut = effect.Release > TimeSpan.Zero
            ? (effect.Duration.TotalSeconds - seconds) / effect.Release.TotalSeconds
            : 1;
        var envelope = Math.Min(1, Math.Min(fadeIn, fadeOut));
        return effect.Amplitude * envelope * Math.Sin(2 * Math.PI * effect.Frequency * seconds);
    }
}
