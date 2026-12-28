using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed partial class EffectEngine
{
    // The game and preview remember their requested Effects. Only the active one drives the hardware.
    private readonly Dictionary<Trigger, TriggerEffect> _applied = [];

    private void OnPositionsChanged(TriggerPositions? positions)
    {
        lock (_lock)
        {
            if (!_controller.IsConnected || positions is null)
                return;
            foreach (var trigger in Triggers)
            {
                var effect = _previews.GetValueOrDefault(trigger) ?? _triggers.GetValueOrDefault(trigger);
                if (effect is TriggerEffect.Automatic automatic)
                    ApplyTrigger(trigger, automatic, positions.Value);
            }
        }
    }

    private void ApplyTrigger(Trigger trigger, TriggerEffect effect, TriggerPositions? sample = null)
    {
        if (!_controller.IsConnected)
            return;
        var previous = _applied.GetValueOrDefault(trigger);
        if (effect is TriggerEffect.Automatic automatic)
            effect = automatic.At((sample ?? _controller.Positions)?.For(trigger) ?? 0, previous);
        if (effect == previous)
            return;
        _applied[trigger] = effect;
        _controller.SetTrigger(trigger, effect);
    }
}
