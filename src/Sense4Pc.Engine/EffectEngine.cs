using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>
/// Turns Game Events into Effects on the controller. Holds no hardware code: it only talks to
/// <see cref="IController"/>.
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
    private TriggerEffect? _rightTrigger;

    public EffectEngine(IController controller)
    {
        _controller = controller;
        _controller.ConnectionChanged += OnConnectionChanged;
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
