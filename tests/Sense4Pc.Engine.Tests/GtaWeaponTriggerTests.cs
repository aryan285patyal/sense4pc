using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public class GtaWeaponTriggerTests
{
    private readonly FakeController _controller = new();
    private static readonly TriggerEffect Pistol = new TriggerEffect.Weapon(4, 6, 6);

    [Fact]
    public void A_lost_initial_location_packet_does_not_leave_the_trigger_engaged()
    {
        var clock = new ManualTime();
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, clock);
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal([Pistol, TriggerEffect.Off], _controller.TriggerWrites.Select(w => w.Effect));
    }

    [Fact]
    public void The_weapon_link_can_activate_again_after_a_drive()
    {
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, new ManualTime());
        var activity = new List<LinkActivity>();
        engine.LinkActivated += activity.Add;
        var pistol = new EquippedWeapon(WeaponClass.Pistol);
        engine.Handle(new PlayerOnFoot());
        engine.Handle(pistol);
        engine.Handle(new PlayerInVehicle());
        engine.Handle(pistol);
        engine.Handle(new PlayerOnFoot());
        engine.Handle(pistol);
        Assert.Equal([pistol, pistol], activity.Select(a => a.GameEvent));
    }

    [Fact]
    public void Leaving_a_vehicle_rearms_the_timeout_even_if_the_next_packet_is_lost()
    {
        var clock = new ManualTime();
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, clock);
        engine.Handle(new PlayerInVehicle());
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        engine.Handle(new PlayerOnFoot());
        Assert.Equal(Pistol, _controller.TriggerWrites.Last().Effect);
        clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(TriggerEffect.Off, _controller.TriggerWrites.Last().Effect);
    }

    [Fact]
    public void Every_armed_class_has_a_distinct_effect_and_unarmed_releases_R2()
    {
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, new ManualTime());
        engine.Handle(new PlayerOnFoot());
        foreach (var weapon in new[] { WeaponClass.Melee, WeaponClass.Pistol, WeaponClass.Rifle,
                     WeaponClass.Shotgun, WeaponClass.Heavy, WeaponClass.None })
            engine.Handle(new EquippedWeapon(weapon));

        var effects = _controller.TriggerWrites.Select(write => write.Effect).ToArray();
        Assert.Equal(6, effects.Distinct().Count());
        Assert.Equal(TriggerEffect.Off, effects[^1]);
    }

    [Fact]
    public void Vehicle_repeats_and_profile_reloads_cannot_reapply_a_weapon()
    {
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, new ManualTime());
        engine.Handle(new PlayerOnFoot());
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        engine.Handle(new PlayerInVehicle());
        engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        engine.Use(Profiles.Gta);
        _controller.Plug(false);
        _controller.Plug(true);
        Assert.Equal([Pistol, TriggerEffect.Off, TriggerEffect.Off],
            _controller.TriggerWrites.Select(w => w.Effect));
        engine.Handle(new PlayerOnFoot());
        Assert.Equal(Profiles.Rifle.HardPoint, _controller.TriggerWrites.Last().Effect);
    }

    [Fact]
    public void A_silent_adapter_releases_R2_and_a_fresh_weapon_sample_restores_it()
    {
        var clock = new ManualTime();
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, clock);
        var pistol = new EquippedWeapon(WeaponClass.Pistol);
        engine.Handle(new PlayerOnFoot());
        engine.Handle(pistol);
        clock.Advance(TimeSpan.FromMilliseconds(400));
        engine.Handle(pistol);
        clock.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Single(_controller.TriggerWrites);
        clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(TriggerEffect.Off, _controller.TriggerWrites.Last().Effect);
        engine.Use(Profiles.Gta);
        engine.Handle(new PlayerOnFoot());
        Assert.Equal(2, _controller.TriggerWrites.Count);
        engine.Handle(pistol);
        Assert.Equal(Pistol, _controller.TriggerWrites.Last().Effect);
    }

    [Fact]
    public async Task The_recorded_drive_releases_R2_until_the_player_gets_out()
    {
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta);
        var recording = Recording.Load(Path.Combine(AppContext.BaseDirectory, "Recordings", "gta-v-story-mode.jsonl"));

        await recording.ReplayAsync(engine.Handle, new SkippingClock(), TestContext.Current.CancellationToken);

        Assert.Equal([TriggerEffect.Off, Pistol, TriggerEffect.Off, Pistol, Profiles.Rifle.HardPoint, Pistol,
            Profiles.Rifle.HardPoint, TriggerEffect.Off], _controller.TriggerWrites.Select(w => w.Effect));
    }
}
