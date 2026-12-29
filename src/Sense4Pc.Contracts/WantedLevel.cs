namespace Sense4Pc.Contracts;

/// <summary>State: the player's wanted level, from zero to five stars.</summary>
public sealed record WantedLevel : State
{
    public WantedLevel(int stars)
    {
        if (stars is < 0 or > 5)
            throw new ArgumentOutOfRangeException(nameof(stars), "Wanted level must be between 0 and 5 stars.");
        Stars = stars;
    }

    public int Stars { get; }
}
