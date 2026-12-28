using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed record LinkActivity(GameEvent GameEvent, DraftLink Link, Grips? Grips);

public sealed partial class EffectEngine
{
    private readonly Dictionary<Type, ProfileLink> _activeLinks = [];

    /// <summary>Raised for matching Moments and changes of State Link, on the thread handling the event.</summary>
    public event Action<LinkActivity>? LinkActivated;

    private LinkActivity? ActivityFor(GameEvent gameEvent, ProfileLink? link, HapticEffect? haptic)
    {
        if (gameEvent is State)
        {
            // On foot and in a vehicle replace each other. Changing RPM keeps the same Link active.
            var slot = gameEvent is PlayerInVehicle ? typeof(PlayerOnFoot) : gameEvent.GetType();
            if (link == null)
                _activeLinks.Remove(slot);
            else if (_activeLinks.GetValueOrDefault(slot) == link)
                return null;
            else
                _activeLinks[slot] = link;
        }

        return link is null || link.Description.Empty || LinkActivated is null
            ? null
            : new LinkActivity(gameEvent, link.Description, haptic?.Grips);
    }
}
