using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed partial class EffectEngine
{
    private bool _inVehicle;
    private readonly TimeProvider _clock;
    private static readonly TimeSpan WeaponTimeout = TimeSpan.FromMilliseconds(500);
    private ITimer? _weaponTimer;
    private long _lastWeapon;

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
        {
            _lastWeapon = _clock.GetTimestamp();
            _weaponTimer ??= _clock.CreateTimer(_ => ExpireWeapon(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _weaponTimer.Change(WeaponTimeout, Timeout.InfiniteTimeSpan);
        }
        return FilterWeaponTriggers(state, outputs);
    }

    // A menu, loading screen or stopped game leaves the adapter silent. Forget the
    // stale weapon so reconnecting or reloading a Profile can't bring it back.
    private void ExpireWeapon()
    {
        lock (_lock)
        {
            if (_clock.GetElapsedTime(_lastWeapon) < WeaponTimeout)
                return;
            _weaponTimer?.Dispose();
            _weaponTimer = null;
            if (_states.OfType<EquippedWeapon>().FirstOrDefault() is not { } weapon)
                return;
            _states.Remove(weapon);
            if (_inVehicle)
                return;
            var outputs = _profile.Resolve(weapon);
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
