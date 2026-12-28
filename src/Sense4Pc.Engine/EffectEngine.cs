using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>
/// Turns Game Events into Effects on the controller, as the current <see cref="Profile"/> says. Holds no
/// hardware code: it only talks to <see cref="IController"/> and <see cref="IHapticOutput"/>.
/// </summary>
/// <remarks>
/// The Engine remembers the trigger Effects the current States call for, writes one only when it
/// changes, and writes them again whenever the controller (re)connects. The latest State wins except
/// for weapon triggers in vehicles, where the equipped weapon is remembered for the return to foot.
/// </remarks>
public sealed partial class EffectEngine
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
        _clock = time ?? TimeProvider.System;
        _haptics = new HapticPlayer(_clock);
        _output = hapticOutput;
        _controller = controller;
        _controller.ConnectionChanged += OnConnectionChanged;
        _controller.PositionsChanged += OnPositionsChanged;
        hapticOutput.Start(_haptics.Render);
    }

    public void Handle(GameEvent gameEvent)
    {
        LinkActivity? activity;
        lock (_lock)
        {
            var outputs = _profile.Resolve(gameEvent);
            var starting = false;
            if (gameEvent is State state)
            {
                outputs = UpdateState(state, outputs);
                if (outputs.Lightbar is { } color)
                    SetLightbar(color);
                foreach (var trigger in Triggers)
                    if (outputs.For(trigger) is { } effect)
                        SetTrigger(trigger, effect);
                if (outputs.DrivesHaptics)
                    starting = _haptics.SetContinuous(outputs.Haptic as HapticEffect.Continuous);
            }
            else if (outputs.Haptic is not null)
            {
                _haptics.Play(outputs.Haptic);
            }
            activity = ActivityFor(gameEvent, outputs, starting);
        }
        if (activity is not null)
            LinkActivated?.Invoke(activity);
    }

    /// <summary>Switches to <paramref name="profile"/>. Triggers change at once; a continuous haptic with its next State.</summary>
    public void Use(Profile profile)
    {
        lock (_lock)
        {
            _profile = profile;
            _triggerLinks.Clear();
            _continuousLink = null;
            _lightbarLink = null;
            var outputs = _states.Select(ResolveState).ToArray();
            var lightbar = outputs.LastOrDefault(output => output.Lightbar is not null);
            if (lightbar.Lightbar is not null || _lightbar is not null)
            {
                _lightbarLink = lightbar.Link;
                SetLightbar(lightbar.Lightbar ?? default);
            }
            foreach (var trigger in Triggers)
            {
                var effect = outputs.Select(output => output.For(trigger)).LastOrDefault(e => e is not null);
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
        if (!_previews.ContainsKey(trigger))
            ApplyTrigger(trigger, effect);
    }

    private void OnConnectionChanged(bool connected)
    {
        lock (_lock)
        {
            if (!connected)
            {
                _previews.Clear();
                _applied.Clear();
                return;
            }
            if (_lightbar is { } color)
                _controller.SetLightbar(color);
            foreach (var trigger in Triggers)
                if (_triggers.TryGetValue(trigger, out var effect))
                    ApplyTrigger(trigger, effect);
        }
    }
}
