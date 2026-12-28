using Sense4Pc.Contracts;
using Sense4Pc.Device;
using System.Text.Json.Nodes;

namespace Sense4Pc.Engine.Tests;

public sealed class AutomaticTests
{
    private const string Settings = """
        {"type":"automatic","start":80,"end":152,"tickStart":80,"hardStrength":255,"tickStrength":255,"rpm":600}
        """;

    [Theory]
    [InlineData("start", 0)]
    [InlineData("end", 80)]
    [InlineData("end", 248)]
    [InlineData("tickStart", 255)]
    [InlineData("hardStrength", 256)]
    [InlineData("tickStrength", 0)]
    [InlineData("rpm", 601)]
    [InlineData("rpm", 1260)]
    public void Invalid_settings_are_rejected_even_on_an_unlinked_effect(string setting, int value)
    {
        var effect = JsonNode.Parse(Settings)!;
        effect[setting] = value;
        var result = Profile.Parse(Profiles.Json("\"pull\":" + effect, ""), "");
        Assert.Null(result.Profile);
        Assert.Contains(setting, Assert.Single(result.Errors));
    }

    [Fact]
    public void A_profile_can_assign_automatic_to_either_trigger()
    {
        var profile = Profiles.Create("\"pull\":" + Settings, """{"on":"playerOnFoot","leftTrigger":"pull","rightTrigger":"pull"}""");
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), profile);
        engine.Handle(new PlayerOnFoot());
        Assert.Equal(2, controller.TriggerWrites.Count);
        Assert.Equal(60, ProfileCatalog.Settings["automatic"]["rpm"].Step);
    }

    [Fact]
    public void The_rifle_switches_immediately_without_flicker_or_more_game_events()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        var rifle = Profiles.Rifle;
        engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        foreach (var position in new byte[] { 160, 161, 159, 160, 153, 152, 159, 160 })
            controller.Move(0, position);
        Assert.Equal([(Trigger.Right, rifle.HardPoint), (Trigger.Right, rifle.Ticks), (Trigger.Right, rifle.HardPoint)],
            controller.TriggerWrites);
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        controller.Move(0, 255);
        Assert.Equal(4, controller.TriggerWrites.Count);
        Assert.Equal(new TriggerEffect.Weapon(4, 6, 6), controller.TriggerWrites.Last().Effect);
    }

    [Fact]
    public void Both_triggers_switch_independently_and_reconnect_with_a_fresh_sample()
    {
        var profile = Profiles.Create("\"pull\":" + Settings, """{"on":"playerOnFoot","leftTrigger":"pull","rightTrigger":"pull"}""");
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), profile);
        var automatic = Profiles.Rifle;
        controller.Move(200, 0);
        engine.Handle(new PlayerOnFoot());
        controller.Move(200, 180);
        controller.Plug(false);
        controller.Plug(true);
        controller.Move(0, 180);
        Assert.Equal([
            (Trigger.Left, automatic.Ticks), (Trigger.Right, automatic.HardPoint),
            (Trigger.Right, automatic.Ticks), (Trigger.Left, automatic.HardPoint),
            (Trigger.Right, automatic.HardPoint), (Trigger.Right, automatic.Ticks)
        ], controller.TriggerWrites);
    }

    [Fact]
    public void A_preview_overrides_the_game_and_restores_the_mode_for_the_current_position()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        var preview = new TriggerEffect.Automatic(40, 100, 50, 150, 220, 900);
        engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        Assert.Null(engine.TryTrigger(Trigger.Right, preview));
        controller.Move(0, 130);
        Assert.Equal(preview.Ticks, controller.TriggerWrites.Last().Effect);
        controller.Move(0, 200);
        engine.StopTryingTrigger(Trigger.Right);
        Assert.Equal(Profiles.Rifle.Ticks, controller.TriggerWrites.Last().Effect);
        Assert.Equal(4, controller.TriggerWrites.Count);
    }

    [Fact]
    public void Changing_the_rate_in_the_gap_keeps_the_trigger_ticking()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        controller.Move(0, 161);
        controller.Move(0, 159);
        var revised = new TriggerEffect.Automatic(80, 152, 80, 255, 255, 900);
        Assert.Null(engine.TryTrigger(Trigger.Right, revised));
        Assert.Equal(revised.Ticks, controller.TriggerWrites.Last().Effect);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    [InlineData(200, false)]
    public void Tick_start_cannot_follow_the_end_in_the_profile_or_editor_schema(int tickStart, bool valid)
    {
        var effect = JsonNode.Parse(Settings)!;
        effect["end"] = 100;
        effect["tickStart"] = tickStart;
        var json = Profiles.Json("\"pull\":" + effect, "");
        var result = Profile.Parse(json, "");
        var schema = Json.Schema.JsonSchema.FromText(ProfileSchema.Json);
        Assert.Equal(valid, schema.Evaluate(JsonNode.Parse(json)).IsValid);
        Assert.Equal(valid, result.Profile != null);
        if (!valid)
            Assert.Contains("tickStart must be at or before end", Assert.Single(result.Errors));
    }

    [Fact]
    public void The_exported_schema_rejects_a_hard_point_that_ends_at_or_before_its_start()
    {
        var schema = Json.Schema.JsonSchema.FromText(ProfileSchema.Json);
        var effect = JsonNode.Parse(Settings)!;
        var json = JsonNode.Parse(Profiles.Json("\"pull\":" + effect, ""))!;
        Assert.True(schema.Evaluate(json).IsValid);
        json["effects"]!["pull"]!["end"] = 80;
        Assert.False(schema.Evaluate(json).IsValid);
        json["effects"]!["pull"]!["end"] = 79;
        Assert.False(schema.Evaluate(json).IsValid);
    }
}
