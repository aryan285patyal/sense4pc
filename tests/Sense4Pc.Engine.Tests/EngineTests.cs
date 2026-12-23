using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public class EngineTests
{
    [Fact]
    public void Equipping_a_pistol_gives_the_right_trigger_a_gun_click()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);

        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));

        Assert.Equal([(Trigger.Right, new TriggerEffect.Weapon(Start: 4, End: 6, Strength: 6))], controller.TriggerWrites);
    }

    [Theory]
    [InlineData(WeaponClass.None)]
    [InlineData(WeaponClass.Melee)]
    public void Holding_nothing_that_fires_releases_the_right_trigger(WeaponClass weaponClass)
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));

        engine.Handle(new EquippedWeapon(weaponClass));

        Assert.Equal((Trigger.Right, TriggerEffect.Off), controller.TriggerWrites[^1]);
    }

    [Theory]
    [InlineData(WeaponClass.Rifle)]
    [InlineData(WeaponClass.Shotgun)]
    public void Long_guns_give_the_right_trigger_resistance(WeaponClass weaponClass)
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);

        engine.Handle(new EquippedWeapon(weaponClass));

        var (trigger, effect) = Assert.Single(controller.TriggerWrites);
        Assert.Equal(Trigger.Right, trigger);
        Assert.NotEqual(TriggerEffect.Off, effect);
    }

    [Fact]
    public void A_repeated_State_is_written_to_the_controller_once()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);

        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));

        Assert.Single(controller.TriggerWrites);
    }

    [Fact]
    public void Reconnecting_the_controller_restores_the_current_trigger_Effect()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));

        controller.Plug(false);
        controller.Plug(true);

        Assert.Equal(2, controller.TriggerWrites.Count);
        Assert.Equal(controller.TriggerWrites[0], controller.TriggerWrites[1]);
    }

    [Fact]
    public void A_State_received_while_disconnected_is_applied_on_connect()
    {
        var controller = new FakeController(connected: false);
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);

        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        controller.Plug(true);

        Assert.Equal([(Trigger.Right, new TriggerEffect.Weapon(4, 6, 6))], controller.TriggerWrites);
    }
}
