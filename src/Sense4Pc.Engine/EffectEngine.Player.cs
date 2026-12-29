using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed partial class EffectEngine
{
    private bool _inVehicle;
    private readonly TimeProvider _clock;
    private static readonly TimeSpan StateTimeout = TimeSpan.FromMilliseconds(500);
    private readonly Dictionary<Type, (ITimer Timer, long LastSeen)> _timeouts = [];

    private ProfileOutputs UpdateState(State state, ProfileOutputs outputs)
    {
        if (state is PlayerInVehicle or PlayerOnFoot)
        {
            _states.RemoveAll(old => old is PlayerInVehicle or PlayerOnFoot);
            var inVehicle = state is PlayerInVehicle;
            if (inVehicle != _inVehicle)
            {
                _inVehicle = inVehicle;
                if (_states.OfType<EquippedWeapon>().FirstOrDefault() is { } weapon)
                {
                    var weaponOutputs = _profile.Resolve(weapon);
                    foreach (var trigger in Triggers)
                    {
                        if (weaponOutputs.For(trigger) is not { } effect || outputs.For(trigger) is not null)
                            continue;
                        if (inVehicle)
                            _triggerLinks.Remove(trigger);
                        SetTrigger(trigger, inVehicle ? TriggerEffect.Off : effect);
                    }
                }
            }
        }
        else
        {
            _states.RemoveAll(old => old.GetType() == state.GetType());
        }

        _states.Add(state);
        if (state is EquippedWeapon || state is PlayerOnFoot && _states.Any(s => s is EquippedWeapon))
            RefreshTimeout(typeof(EquippedWeapon));
        if (outputs.Lightbar is not null)
            RefreshTimeout(state.GetType());
        return FilterWeaponTriggers(state, outputs);
    }

    private void RefreshTimeout(Type type)
    {
        var timer = _timeouts.GetValueOrDefault(type).Timer ??
            _clock.CreateTimer(_ => ExpireState(type), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _timeouts[type] = (timer, _clock.GetTimestamp());
        timer.Change(StateTimeout, Timeout.InfiniteTimeSpan);
    }

    // A menu, loading screen or stopped game leaves the adapter silent. Forget stale
    // States so reconnecting or reloading a Profile can't bring them back.
    private void ExpireState(Type type)
    {
        lock (_lock)
        {
            if (!_timeouts.TryGetValue(type, out var timeout) || _clock.GetElapsedTime(timeout.LastSeen) < StateTimeout)
                return;
            _timeouts.Remove(type);
            timeout.Timer.Dispose();
            if (_states.FirstOrDefault(s => s.GetType() == type) is not { } state)
                return;
            _states.Remove(state);
            var outputs = _profile.Resolve(state);
            if (outputs.Lightbar is not null && _lightbarLink == outputs.Link)
            {
                _lightbarLink = null;
                SetLightbar(default);
            }
            if (state is not EquippedWeapon || _inVehicle)
                return;
            foreach (var trigger in Triggers)
            {
                if (outputs.For(trigger) is not null && _triggers.GetValueOrDefault(trigger) == outputs.For(trigger))
                {
                    _triggerLinks.Remove(trigger);
                    SetTrigger(trigger, TriggerEffect.Off);
                }
            }
        }
    }

    private ProfileOutputs ResolveState(State state) => FilterWeaponTriggers(state, _profile.Resolve(state));

    // GTA keeps reporting the equipped weapon throughout the drive. A repeat must not
    // reapply its resistance or displace a pedal Effect from another State.
    private ProfileOutputs FilterWeaponTriggers(State state, ProfileOutputs outputs) =>
        _inVehicle && state is EquippedWeapon ? outputs with { Left = null, Right = null } : outputs;
}
