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
    private double _phase, _frequency;
    /// <summary>The continuous Effect's current amplitude in each Grip.</summary>
    private double _left, _right;

    /// <summary>Plays a pulse or a Sound from its start.</summary>
    public void Play(HapticEffect effect)
    {
        lock (_lock)
            (_once, _position, _lastActive) = (effect, 0, time.GetTimestamp());
    }

    /// <summary>Plays <paramref name="effect"/> from now on, or stops with null. Call again for every State received.</summary>
    /// <returns>Whether a continuous Effect is starting after silence.</returns>
    public bool SetContinuous(HapticEffect.Continuous? effect)
    {
        lock (_lock)
        {
            var starting = effect != null && (_continuous == null || time.GetElapsedTime(_lastState) > MaxStateAge);
            (_continuous, _lastState) = (effect, time.GetTimestamp());
            return starting;
        }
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
                var (underLeft, underRight) = NextContinuous();
                samples[i] = (float)Math.Clamp(left + underLeft, -1, 1);
                samples[i + 1] = (float)Math.Clamp(right + underRight, -1, 1);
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
                return In(pulse.Grips, sample, sample);
            case HapticEffect.Sound sound when 2 * position + 1 < sound.Samples.Length:
                return In(sound.Grips, sound.Volume * sound.Samples[2 * position], sound.Volume * sound.Samples[2 * position + 1]);
            default:
                _once = null;
                return (0, 0);
        }
    }

    private (double Left, double Right) NextContinuous()
    {
        var amplitude = _once is null && _continuous is not null ? _continuous.Amplitude : 0;
        var (left, right) = In(_continuous?.Grips ?? Grips.Both, amplitude, amplitude);
        var isSilent = _left == 0 && _right == 0;
        if (_continuous is not null)
            _frequency = isSilent ? _continuous.Frequency : _frequency + Glide * (_continuous.Frequency - _frequency);
        (_left, _right) = (GlideTo(left, _left), GlideTo(right, _right));
        if (_left == 0 && _right == 0)
        {
            _phase = 0;
            return (0, 0);
        }
        _phase = (_phase + _frequency / IHapticOutput.SampleRate) % 1;
        var wave = Math.Sin(2 * Math.PI * _phase);
        return (_left * wave, _right * wave);
    }

    private static double GlideTo(double target, double current)
    {
        var next = current + Glide * (target - current);
        return target == 0 && next < 0.0001 ? 0 : next;
    }

    private static (double Left, double Right) In(Grips grips, double left, double right) =>
        (grips.HasFlag(Grips.Left) ? left : 0, grips.HasFlag(Grips.Right) ? right : 0);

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
