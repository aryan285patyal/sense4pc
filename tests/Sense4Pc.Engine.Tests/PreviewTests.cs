using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public sealed class PreviewTests
{
    private readonly FakeController _controller = new();
    private readonly FakeHapticOutput _audio = new();
    private readonly EffectEngine _engine;

    public PreviewTests() => _engine = new EffectEngine(_controller, _audio, Profiles.Gta);

    [Fact]
    public void Preview_holds_the_trigger_until_stopped_and_restores_the_latest_game_request()
    {
        var first = new TriggerEffect.Resistance(1, 2);
        var second = new TriggerEffect.Resistance(1, 8);
        Assert.Null(_engine.TryTrigger(Trigger.Right, first));
        _engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        Assert.Null(_engine.TryTrigger(Trigger.Right, second));
        _engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        _engine.StopTryingTrigger(Trigger.Right);
        _engine.StopTryingTrigger(Trigger.Right);
        Assert.Equal([(Trigger.Right, first), (Trigger.Right, second), (Trigger.Right, new TriggerEffect.Automatic(80, 152, 80, 255, 255, 600).HardPoint)],
            _controller.TriggerWrites);
    }

    [Fact]
    public void An_unlinked_haptic_plays_once_on_the_chosen_grip_without_a_game()
    {
        var sound = new HapticEffect.Sound([0.25f, 0.5f], 1) { Grips = Grips.Right };
        Assert.Null(_engine.TryHaptic(sound));
        _audio.Pull(1);
        Assert.Equal(0.5f, _audio.Right[0]);
        Assert.All(_audio.Right.Skip(1), sample => Assert.Equal(0, sample));
        Assert.All(_audio.Left, sample => Assert.Equal(0, sample));

        _audio.IsAvailable = false;
        Assert.Equal(_audio.Status, _engine.TryHaptic(sound));
        _controller.Plug(false);
        Assert.Equal(_controller.Status, _engine.TryHaptic(sound));
        Assert.Equal(_controller.Status, _engine.TryTrigger(Trigger.Left, TriggerEffect.Off));
    }

    [Fact]
    public async Task Replay_reports_the_matching_links_once_per_state_change()
    {
        var activity = new List<LinkActivity>();
        _engine.LinkActivated += activity.Add;
        var recording = Recording.Load(Path.Combine(AppContext.BaseDirectory, "Recordings", "weapon-swap.jsonl"));
        await recording.ReplayAsync(_engine.Handle, new SkippingClock(), TestContext.Current.CancellationToken);

        Assert.Equal(["pistol-trigger", "rifle-trigger"], activity.Select(a => a.Link.RightTrigger));
        Assert.Equal(new EquippedWeapon(WeaponClass.Pistol), activity[0].GameEvent);
        Assert.Null(activity[0].Grips);
        _engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        Assert.Equal(3, activity.Count);
    }

    [Fact]
    public void Each_shot_is_reported_but_repeated_rpm_and_previews_do_not_flood_the_ui()
    {
        var activity = new List<LinkActivity>();
        _engine.LinkActivated += activity.Add;
        _engine.TryTrigger(Trigger.Left, TriggerEffect.Off);
        _engine.TryHaptic(new HapticEffect.Sound([0, 1], 1));
        _engine.Handle(new VehicleTelemetry(0.1));
        _engine.Handle(new VehicleTelemetry(0.2));
        _engine.Handle(new WeaponFired(WeaponClass.Shotgun));
        _engine.Handle(new WeaponFired(WeaponClass.Shotgun));

        Assert.Equal(["engine", "shotgun-shot", "shotgun-shot"], activity.Select(a => a.Link.Haptic));
        Assert.Equal("shotgun", activity[1].Link.Weapon);
        Assert.Equal(Grips.Both, activity[1].Grips);
    }

    [Fact]
    public void Stopping_without_a_game_releases_only_the_selected_trigger()
    {
        var preview = new TriggerEffect.Resistance(2, 5);
        Assert.Null(_engine.TryTrigger(Trigger.Left, preview));
        Assert.Null(_engine.TryTrigger(Trigger.Right, preview));
        _engine.StopTryingTrigger(Trigger.Left);
        Assert.Equal([(Trigger.Left, preview), (Trigger.Right, preview), (Trigger.Left, TriggerEffect.Off)],
            _controller.TriggerWrites);
        _controller.Plug(false);
        _controller.Plug(true);
        _engine.StopTryingTrigger(Trigger.Right);
        Assert.Equal(3, _controller.TriggerWrites.Count);
    }

    [Fact]
    public void Switching_profiles_during_preview_updates_the_restored_effect()
    {
        _engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        var preview = new TriggerEffect.Resistance(1, 4);
        Assert.Null(_engine.TryTrigger(Trigger.Right, preview));
        _engine.Use(Profile.Parse("""{"game":"gta-v-enhanced","profileVersion":1,"effects":{},"links":[]}""", "").Profile!);
        Assert.Equal(preview, _controller.TriggerWrites.Last().Effect);
        _engine.StopTryingTrigger(Trigger.Right);
        Assert.Equal(TriggerEffect.Off, _controller.TriggerWrites.Last().Effect);
    }

    [Fact]
    public void A_disconnect_during_a_preview_write_reports_the_failure()
    {
        _controller.DisconnectOnWrite = true;
        Assert.Equal("Disconnected", _engine.TryTrigger(Trigger.Left, new TriggerEffect.Resistance(1, 5)));
    }

    [Fact]
    public void A_continuous_link_activates_again_after_its_timeout()
    {
        var clock = new ManualTime();
        var engine = new EffectEngine(_controller, _audio, Profiles.Gta, clock);
        var activity = new List<LinkActivity>();
        engine.LinkActivated += activity.Add;
        engine.Handle(new VehicleTelemetry(0.5));
        clock.Advance(TimeSpan.FromSeconds(1));
        _audio.Pull(1);
        engine.Handle(new VehicleTelemetry(0.5));
        Assert.Equal(2, activity.Count);
    }

    [Fact]
    public void A_state_reclaims_a_trigger_after_another_state_took_it_over()
    {
        var profile = Profile.Parse("""
            {"game":"gta-v-enhanced","profileVersion":1,
             "effects":{"pull":{"type":"resistance","position":1,"strength":4},"off":{"type":"off"}},
             "links":[{"on":"equippedWeapon","rightTrigger":"pull"},{"on":"playerOnFoot","rightTrigger":"off"}]}
            """, "").Profile!;
        _engine.Use(profile);
        var activity = new List<LinkActivity>();
        _engine.LinkActivated += activity.Add;
        var weapon = new EquippedWeapon(WeaponClass.Pistol);
        _engine.Handle(weapon);
        _engine.Handle(new PlayerOnFoot());
        _engine.Handle(weapon);
        Assert.Equal(["pull", "off", "pull"], activity.Select(a => a.Link.RightTrigger));
    }
}
