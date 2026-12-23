using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>
/// Turns Game Events into Effects on the controller, as the current <see cref="Profile"/> says. Holds no
/// hardware code: it only talks to <see cref="IController"/> and <see cref="IHapticOutput"/>.
/// </summary>
/// <remarks>
/// The Engine remembers the trigger Effects the current States call for, writes one only when it
/// changes, and writes them again whenever the controller (re)connects. When two types of State drive
/// the same output, the latest one wins until priorities exist (#6).
/// </remarks>
public sealed class EffectEngine
{
    private static readonly Trigger[] Triggers = Enum.GetValues<Trigger>();

    private readonly IController _controller;
    private readonly Lock _lock = new();
    private readonly HapticPlayer _haptics;
    private readonly Dictionary<Trigger, TriggerEffect> _triggers = [];
    /// <summary>The last State of each type, oldest first.</summary>
    private readonly List<State> _states = [];
    private Profile _profile;

    public EffectEngine(IController controller, IHapticOutput hapticOutput, Profile profile, TimeProvider? time = null)
    {
        _profile = profile;
        _haptics = new HapticPlayer(time ?? TimeProvider.System);
        _controller = controller;
        _controller.ConnectionChanged += OnConnectionChanged;
        hapticOutput.Start(_haptics.Render);
    }

    public void Handle(GameEvent gameEvent)
    {
        lock (_lock)
        {
            var haptic = _profile.HapticFor(gameEvent);
            if (gameEvent is State state)
            {
                _states.RemoveAll(old => old.GetType() == state.GetType());
                _states.Add(state);
                foreach (var trigger in Triggers)
                    if (_profile.TriggerEffectFor(state, trigger) is { } effect)
                        SetTrigger(trigger, effect);
                if (_profile.HasHapticFor(state))
                    _haptics.SetContinuous(haptic as HapticEffect.Continuous);
            }
            else if (haptic is not null)
            {
                _haptics.Play(haptic);
            }
        }
    }

    /// <summary>Switches to <paramref name="profile"/>. Triggers change at once; a continuous haptic with its next State.</summary>
    public void Use(Profile profile)
    {
        lock (_lock)
        {
            _profile = profile;
            foreach (var trigger in Triggers)
            {
                var effect = _states.Select(state => profile.TriggerEffectFor(state, trigger)).LastOrDefault(e => e is not null);
                if (effect is not null || _triggers.ContainsKey(trigger))
                    SetTrigger(trigger, effect ?? TriggerEffect.Off);
            }
        }
    }

    private void SetTrigger(Trigger trigger, TriggerEffect effect)
    {
        if (_triggers.GetValueOrDefault(trigger) == effect)
            return;
        _triggers[trigger] = effect;
        _controller.SetTrigger(trigger, effect);
    }

    private void OnConnectionChanged(bool connected)
    {
        if (!connected)
            return;
        lock (_lock)
        {
            foreach (var (trigger, effect) in _triggers)
                _controller.SetTrigger(trigger, effect);
        }
    }
}
