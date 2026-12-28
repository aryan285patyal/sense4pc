using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed partial class EffectEngine
{
    private readonly IHapticOutput _output;
    private readonly Dictionary<Trigger, TriggerEffect> _previews = [];

    /// <summary>Holds an unsaved Effect while the game keeps updating its own trigger request.</summary>
    public string? TryTrigger(Trigger trigger, TriggerEffect effect)
    {
        lock (_lock)
        {
            if (!_controller.IsConnected)
                return _controller.Status;
            if (_previews.GetValueOrDefault(trigger) != effect)
            {
                _previews[trigger] = effect;
                _controller.SetTrigger(trigger, effect);
                if (!_controller.IsConnected)
                    return _controller.Status;
            }
            return null;
        }
    }

    public void StopTryingTrigger(Trigger trigger)
    {
        lock (_lock)
        {
            if (_previews.Remove(trigger))
                _controller.SetTrigger(trigger, _triggers.GetValueOrDefault(trigger) ?? TriggerEffect.Off);
        }
    }

    public string? TryHaptic(HapticEffect effect)
    {
        lock (_lock)
        {
            if (!_controller.IsConnected)
                return _controller.Status;
            if (!_output.IsAvailable)
                return _output.Status;
            if (effect is HapticEffect.Continuous)
                return "Only pulses and Sounds can be tried.";
            _haptics.Play(effect);
            return null;
        }
    }
}
