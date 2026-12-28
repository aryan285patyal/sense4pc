namespace Sense4Pc.Device;

public abstract partial record TriggerEffect
{
    /// <summary>Two USB modes, selected by the Engine as the finger crosses the hard point.</summary>
    public sealed record Automatic : TriggerEffect
    {
        public const int Margin = 8;
        public const int MaximumEnd = byte.MaxValue - Margin;
        public const int MinimumRpm = 300;
        public const int MaximumRpm = 1200;
        public const int RpmStep = 60;

        public Automatic(int start, int end, int tickStart, int hardStrength, int tickStrength, int rpm)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(start, 1);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(end, start);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(end, MaximumEnd);
            ArgumentOutOfRangeException.ThrowIfLessThan(tickStart, 1);
            if (tickStart > end)
                throw new ArgumentOutOfRangeException(nameof(tickStart), "tickStart must be at or before end.");
            ArgumentOutOfRangeException.ThrowIfLessThan(hardStrength, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(hardStrength, byte.MaxValue);
            ArgumentOutOfRangeException.ThrowIfLessThan(tickStrength, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(tickStrength, byte.MaxValue);
            ArgumentOutOfRangeException.ThrowIfLessThan(rpm, MinimumRpm);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(rpm, MaximumRpm);
            if (rpm % RpmStep != 0)
                throw new ArgumentOutOfRangeException(nameof(rpm), "Use a whole number of ticks per second.");

            End = end;
            HardPoint = new RawWeapon((byte)start, (byte)end, (byte)hardStrength);
            Ticks = new RawVibration((byte)(rpm / RpmStep), (byte)tickStrength, (byte)tickStart);
        }

        public TriggerEffect At(byte position, TriggerEffect? previous)
        {
            // Changing speed or strength must preserve the current mode inside the gap.
            return position > End + Margin || (position > End && previous is RawVibration)
                ? Ticks
                : HardPoint;
        }

        public int End { get; }
        public TriggerEffect HardPoint { get; }
        public TriggerEffect Ticks { get; }
    }

    internal sealed record RawWeapon(byte Start, byte End, byte Strength) : TriggerEffect;
    internal sealed record RawVibration(byte Hertz, byte Strength, byte Start) : TriggerEffect;
}
