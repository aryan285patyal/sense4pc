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
                    ApplyTrigger(trigger, automatic);
            }
        }
    }

    private void ApplyTrigger(Trigger trigger, TriggerEffect effect)
    {
        if (!_controller.IsConnected)
            return;
        var previous = _applied.GetValueOrDefault(trigger);
        if (effect is TriggerEffect.Automatic automatic)
        {
            var position = _controller.Positions?.For(trigger) ?? 0;
            // Hold the previous mode in the gap. A fresh Effect starts at the hard point.
            var ticking = position > automatic.End + TriggerEffect.Automatic.Margin ||
                (position > automatic.End && previous == automatic.Ticks);
            effect = ticking ? automatic.Ticks : automatic.HardPoint;
        }
        if (effect == previous)
            return;
        _applied[trigger] = effect;
        _controller.SetTrigger(trigger, effect);
    }
}
