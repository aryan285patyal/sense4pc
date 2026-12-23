using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>
/// Turns Game Events into Effects on the controller. Holds no hardware code: it only talks to
/// <see cref="IController"/> and <see cref="IHapticOutput"/>.
/// </summary>
/// <remarks>
/// Which Effect each Game Event gets is hardcoded until Profiles exist. The Engine remembers the trigger Effect the
/// current State calls for, writes it only when it changes, and writes it again whenever the
/// controller (re)connects.
/// </remarks>
public sealed class EffectEngine
{
    private readonly IController _controller;
    private readonly Lock _lock = new();
    private readonly HapticPlayer _haptics;
    private TriggerEffect? _rightTrigger;

    public EffectEngine(IController controller, IHapticOutput hapticOutput, TimeProvider? time = null)
    {
        _haptics = new HapticPlayer(time ?? TimeProvider.System);
        _controller = controller;
        _controller.ConnectionChanged += OnConnectionChanged;
        hapticOutput.Start(_haptics.Render);
    }

    public void Handle(GameEvent gameEvent)
    {
        lock (_lock)
        {
            switch (gameEvent)
            {
                case EquippedWeapon equipped:
                    SetRightTrigger(RightTriggerFor(equipped.WeaponClass));
                    break;
                case WeaponFired fired:
                    if (HapticFor(fired.WeaponClass) is { } effect)
                        _haptics.Play(effect);
                    break;
            }
        }
    }

    private static TriggerEffect RightTriggerFor(WeaponClass weaponClass) => weaponClass switch
    {
        WeaponClass.Pistol => new TriggerEffect.Weapon(Start: 4, End: 6, Strength: 6),
        WeaponClass.Rifle => new TriggerEffect.Resistance(Position: 3, Strength: 4),
        WeaponClass.Shotgun => new TriggerEffect.Resistance(Position: 2, Strength: 7),
        _ => TriggerEffect.Off,
    };

    private static HapticEffect? HapticFor(WeaponClass weaponClass) => weaponClass switch
    {
        WeaponClass.Pistol => new HapticEffect(Frequency: 160, Amplitude: 0.8, Attack: Ms(2), Release: Ms(40), Duration: Ms(60)),
        WeaponClass.Rifle => new HapticEffect(Frequency: 130, Amplitude: 0.9, Attack: Ms(2), Release: Ms(30), Duration: Ms(50)),
        WeaponClass.Shotgun => new HapticEffect(Frequency: 70, Amplitude: 1.0, Attack: Ms(2), Release: Ms(100), Duration: Ms(140)),
        _ => null,
    };

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private void SetRightTrigger(TriggerEffect effect)
    {
        if (effect == _rightTrigger)
            return;
        _rightTrigger = effect;
        _controller.SetTrigger(Trigger.Right, effect);
    }

    private void OnConnectionChanged(bool connected)
    {
        if (!connected)
            return;
        lock (_lock)
        {
            if (_rightTrigger is not null)
                _controller.SetTrigger(Trigger.Right, _rightTrigger);
        }
    }
}
