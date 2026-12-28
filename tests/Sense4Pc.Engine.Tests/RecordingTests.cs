using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public class RecordingTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Recordings", name);

    [Fact]
    public void Gta_story_mode_keeps_reporting_the_pistol_during_the_drive()
    {
        var events = Recording.Load(Fixture("gta-v-story-mode.jsonl")).Events.Select(e => e.GameEvent).ToList();
        var entry = events.FindIndex(e => e is PlayerInVehicle);
        Assert.True(entry > 0);
        var exit = events.FindIndex(entry, e => e is PlayerOnFoot);
        Assert.True(exit > entry);

        var weapons = events[entry..exit].OfType<EquippedWeapon>().ToList();
        Assert.Equal(93, weapons.Count);
        Assert.All(weapons, weapon => Assert.Equal(WeaponClass.Pistol, weapon.WeaponClass));
    }

    [Fact]
    public async Task Replaying_a_Recording_through_the_Engine_produces_its_Effects()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        var recording = Recording.Load(Fixture("weapon-swap.jsonl"));

        await recording.ReplayAsync(engine.Handle, new SkippingClock(), TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                (Trigger.Right, new TriggerEffect.Weapon(Start: 4, End: 6, Strength: 6)),
                (Trigger.Right, Profiles.Rifle.HardPoint),
                (Trigger.Right, TriggerEffect.Off),
            ],
            controller.TriggerWrites);
    }

    [Fact]
    public async Task Replay_keeps_the_relative_timing()
    {
        var clock = new SkippingClock();
        var arrivals = new List<double>();

        await Recording.Load(Fixture("weapon-swap.jsonl")).ReplayAsync(
            _ => arrivals.Add(clock.Now.TotalMilliseconds), clock, TestContext.Current.CancellationToken);

        Assert.Equal([0, 100, 1500, 4000], arrivals);
    }

    [Fact]
    public void Captured_Game_Events_load_back_with_their_timing_from_the_first_one()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "session.jsonl");
        var clock = new SkippingClock();
        using (var writer = RecordingWriter.Create(path, clock))
        {
            clock.Advance(TimeSpan.FromSeconds(30));
            writer.Write(new EquippedWeapon(WeaponClass.Pistol));
            clock.Advance(TimeSpan.FromMilliseconds(16.625));
            writer.Write(new EquippedWeapon(WeaponClass.Rifle));
        }

        Assert.Equal(
            [
                new RecordedGameEvent(TimeSpan.Zero, new EquippedWeapon(WeaponClass.Pistol)),
                new RecordedGameEvent(TimeSpan.FromMilliseconds(16.625), new EquippedWeapon(WeaponClass.Rifle)),
            ],
            Recording.Load(path).Events);
    }

    [Fact]
    public void A_Game_Event_arriving_after_recording_stopped_is_left_out()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "session.jsonl");
        var writer = RecordingWriter.Create(path, new SkippingClock());
        writer.Dispose();

        writer.Write(new EquippedWeapon(WeaponClass.Pistol));

        Assert.Empty(Recording.Load(path).Events);
    }

    [Fact]
    public void A_Recording_from_an_incompatible_schema_version_is_refused_clearly()
    {
        var error = LoadError("""{"schemaVersion":2}""", """{"atMs":0,"event":{"schemaVersion":2,"type":"teleported"}}""");

        Assert.Equal(
            "This Recording uses Game Event schema version 2, but this version of sense-4-pc only understands version 1.",
            error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("[]")]
    [InlineData("""{"some":"json"}""")]
    public void A_file_that_is_not_a_Recording_is_refused(string header)
    {
        Assert.Contains("not a Recording", LoadError(header));
    }

    [Theory]
    [InlineData("""{"atMs":5,"eve""", "Line 3")]
    [InlineData("[]", "Line 3")]
    [InlineData("""{"event":{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"none"}}""", "atMs")]
    [InlineData("""{"atMs":1e300,"event":{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"none"}}""", "atMs")]
    [InlineData("""{"atMs":4,"event":{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"none"}}""", "atMs")]
    [InlineData("""{"atMs":5}""", "event")]
    [InlineData("""{"atMs":5,"event":{"schemaVersion":1,"type":"teleported"}}""", "teleported")]
    public void A_damaged_Recording_is_refused_naming_the_line(string line, string reasonMentions)
    {
        var error = LoadError(
            """{"schemaVersion":1}""",
            """{"atMs":5,"event":{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}}""",
            line);

        Assert.StartsWith("Line 3", error);
        Assert.Contains(reasonMentions, error);
    }

    [Fact]
    public void A_last_line_cut_off_mid_write_does_not_cost_the_rest_of_the_Recording()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "crashed.jsonl");
        File.WriteAllText(path, """
            {"schemaVersion":1}
            {"atMs":0,"event":{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}}
            {"atMs":5,"eve
            """);

        Assert.Equal([new RecordedGameEvent(TimeSpan.Zero, new EquippedWeapon(WeaponClass.Pistol))], Recording.Load(path).Events);
    }

    private static string LoadError(params string[] lines)
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "bad.jsonl");
        File.WriteAllLines(path, lines);
        return Assert.Throws<InvalidDataException>(() => Recording.Load(path)).Message;
    }
}
