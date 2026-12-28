using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed record LinkActivity(GameEvent GameEvent, DraftLink Link, Grips? Grips);

public sealed partial class EffectEngine
{
    private readonly Dictionary<Trigger, ProfileLink?> _triggerLinks = [];
    private ProfileLink? _continuousLink;

    /// <summary>Raised for matching Moments and changes of State Link, on the thread handling the event.</summary>
    public event Action<LinkActivity>? LinkActivated;

    private LinkActivity? ActivityFor(GameEvent gameEvent, ProfileOutputs outputs, bool starting)
    {
        var link = outputs.Link;
        if (gameEvent is State)
        {
            // Track the last Link per output. A different State can take over the same trigger.
            var changed = starting || outputs.Lightbar is not null && _lightbarLink != link;
            if (outputs.Lightbar is not null)
                _lightbarLink = link;
            foreach (var trigger in Triggers)
            {
                if (outputs.For(trigger) is null)
                    continue;
                var next = link?.For(trigger) is null ? null : link;
                changed |= _triggerLinks.GetValueOrDefault(trigger) != next;
                _triggerLinks[trigger] = next;
            }
            if (outputs.DrivesHaptics)
            {
                var next = outputs.Haptic is null ? null : link;
                changed |= _continuousLink != next;
                _continuousLink = next;
            }
            if (!changed)
                return null;
        }

        return link is null || link.Description.Empty || LinkActivated is null
            ? null
            : new LinkActivity(gameEvent, link.Description, outputs.Haptic?.Grips);
    }
}
