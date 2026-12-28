namespace Sense4Pc.Device;

public enum Trigger
{
    Left,
    Right,
}

/// <summary>
/// An Effect that sets a trigger's resistance. Positions are the trigger's 10 travel zones,
/// 0 (released) to 9 (fully pulled); strengths run 1 (lightest) to 8 (strongest).
/// </summary>
public abstract partial record TriggerEffect
{
    private protected TriggerEffect() { }

    /// <summary>No resistance.</summary>
    public static TriggerEffect Off { get; } = new OffEffect();

    private sealed record OffEffect : TriggerEffect;

    /// <summary>Constant resistance from <paramref name="Position"/> to the end of travel.</summary>
    public sealed record Resistance : TriggerEffect
    {
        public Resistance(int Position, int Strength)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(Position, 0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(Position, 9);
            ArgumentOutOfRangeException.ThrowIfLessThan(Strength, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(Strength, 8);
            (this.Position, this.Strength) = (Position, Strength);
        }

        public int Position { get; }
        public int Strength { get; }
    }

    /// <summary>Resistance between <paramref name="Start"/> and <paramref name="End"/> that gives way with a click, like a gun trigger.</summary>
    public sealed record Weapon : TriggerEffect
    {
        public Weapon(int Start, int End, int Strength)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(Start, 2);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(Start, 7);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(End, Start);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(End, 8);
            ArgumentOutOfRangeException.ThrowIfLessThan(Strength, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(Strength, 8);
            (this.Start, this.End, this.Strength) = (Start, End, Strength);
        }

        public int Start { get; }
        public int End { get; }
        public int Strength { get; }
    }
}
