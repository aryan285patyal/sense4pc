using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public class ProfileEffectTests
{
    private const string Hum = """ "hum": {"type":"continuous","frequency":{"from":"rpm","in":[0,1],"out":[50,150]},"amplitude":{"from":"rpm","in":[0,1],"out":[0.2,0.6]}} """;
    private const string DriveHum = """ {"on":"vehicleTelemetry","haptic":"hum"} """;

    [Fact]
    public void A_trigger_strength_can_follow_a_value()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Create(
            """ "pedal": {"type":"resistance","position":2,"strength":{"from":"rpm","in":[0.2,1],"out":[0,8]}} """,
            """ {"on":"vehicleTelemetry","leftTrigger":"pedal"} """));

        foreach (var rpm in new[] { 0.1, 0.6, 1.0, 5.0 })
            engine.Handle(new VehicleTelemetry(rpm));

        // Half of 0.2-1 is strength 4; beyond the range it stays at the end, and strength 0 is no resistance.
        Assert.Equal(
            [
                (Trigger.Left, TriggerEffect.Off),
                (Trigger.Left, new TriggerEffect.Resistance(Position: 2, Strength: 4)),
                (Trigger.Left, new TriggerEffect.Resistance(Position: 2, Strength: 8)),
            ],
            controller.TriggerWrites);
    }

    [Theory]
    [InlineData(0.0, 50, 0.2)]
    [InlineData(0.5, 100, 0.4)]
    [InlineData(1.0, 150, 0.6)]
    public void A_continuous_haptic_follows_a_value(double rpm, int frequency, float amplitude)
    {
        var (engine, haptics, _) = Start(Profiles.Create(Hum, DriveHum));

        engine.Handle(new VehicleTelemetry(rpm));
        haptics.Pull(milliseconds: 100);
        haptics.Left.Clear();
        haptics.Pull(milliseconds: 1000);

        Assert.InRange(Cycles(haptics.Left), frequency - 1, frequency + 1);
        Assert.InRange(haptics.Left.Max(), amplitude * 0.98f, amplitude * 1.01f);
    }

    [Fact]
    public void A_continuous_haptic_changes_without_clicking()
    {
        var (engine, haptics, _) = Start(Profiles.Create(Hum, DriveHum));

        for (var i = 0; i < 40; i++)
        {
            engine.Handle(new VehicleTelemetry(i % 2));
            haptics.Pull(milliseconds: 13);
        }

        // The steepest a 150 Hz sine at 0.6 gets is 0.012 per sample; a click is a jump far above that.
        Assert.True(haptics.Left.Zip(haptics.Left.Skip(1), (a, b) => Math.Abs(a - b)).Max() < 0.02f);
    }

    [Fact]
    public void A_continuous_haptic_stops_when_its_State_stops_arriving()
    {
        var (engine, haptics, time) = Start(Profiles.Create(Hum, DriveHum));
        engine.Handle(new VehicleTelemetry(1));
        haptics.Pull(milliseconds: 100);

        time.Advance(TimeSpan.FromSeconds(1));
        haptics.Pull(milliseconds: 100);
        haptics.Left.Clear();
        haptics.Pull(milliseconds: 100);

        Assert.All(haptics.Left, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void A_continuous_haptic_stops_when_its_State_no_longer_matches()
    {
        var (engine, haptics, _) = Start(Profiles.Create(
            """ "aim": {"type":"continuous","frequency":80,"amplitude":0.5} """,
            """ {"on":"equippedWeapon","when":{"weaponClass":"rifle"},"haptic":"aim"} """));
        engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        haptics.Pull(milliseconds: 100);
        Assert.True(haptics.Left.Max() > 0.4f);

        engine.Handle(new EquippedWeapon(WeaponClass.None));
        haptics.Pull(milliseconds: 100);
        haptics.Left.Clear();
        haptics.Pull(milliseconds: 100);

        Assert.All(haptics.Left, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void A_shot_plays_over_the_engine_and_the_engine_comes_back()
    {
        var (engine, haptics, _) = Start(Profiles.Gta);
        engine.Handle(new VehicleTelemetry(0));
        haptics.Pull(milliseconds: 100);

        engine.Handle(new WeaponFired(WeaponClass.Shotgun));
        haptics.Pull(milliseconds: 140);
        Assert.True(haptics.Left.Skip(100 * 48).Max() > 0.95f);
        haptics.Left.Clear();
        haptics.Pull(milliseconds: 100);

        Assert.InRange(haptics.Left.Skip(30 * 48).Max(), 0.13f, 0.16f);
    }

    [Fact]
    public void A_Sound_plays_once_with_its_two_channels_in_the_two_grips()
    {
        using var directory = new TemporaryDirectory();
        // 20 ms at 24 kHz: left half as strong as full scale, right a quarter, negative.
        WriteWav(Path.Combine(directory.Path, "thump.wav"), sampleRate: 24000, channels: 2,
            Enumerable.Range(0, 480).SelectMany(_ => new short[] { 16384, -8192 }).ToArray());
        var (engine, haptics, _) = Start(Profiles.Create(
            """ "thump": {"type":"sound","file":"thump.wav","volume":0.5} """,
            """ {"on":"weaponFired","haptic":"thump"} """, directory.Path));

        engine.Handle(new WeaponFired(WeaponClass.Pistol));
        haptics.Pull(milliseconds: 50);

        Assert.All(haptics.Left.Take(19 * 48), sample => Assert.Equal(0.25f, sample, 0.001f));
        Assert.All(haptics.Right.Take(19 * 48), sample => Assert.Equal(-0.125f, sample, 0.001f));
        Assert.All(haptics.Left.Skip(20 * 48), sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void A_mono_Sound_plays_in_both_grips()
    {
        using var directory = new TemporaryDirectory();
        WriteWav(Path.Combine(directory.Path, "thump.wav"), 48000, channels: 1, Enumerable.Repeat((short)16384, 480).ToArray());
        var (engine, haptics, _) = Start(Profiles.Create(
            """ "thump": {"type":"sound","file":"thump.wav"} """, """ {"on":"weaponFired","haptic":"thump"} """, directory.Path));

        engine.Handle(new WeaponFired(WeaponClass.Pistol));
        haptics.Pull(milliseconds: 10);

        Assert.Equal(0.5f, haptics.Left[100], 0.001f);
        Assert.Equal(haptics.Left, haptics.Right);
    }

    [Theory]
    [InlineData("")]
    [InlineData("RIFF")]
    [InlineData("this is certainly not a sound file, but it is long enough to look like one")]
    public void A_Sound_that_is_not_a_WAV_file_is_a_readable_error(string content)
    {
        using var directory = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "thump.wav"), content);

        var result = Profile.Parse(Profiles.Json(""" "thump": {"type":"sound","file":"thump.wav"} """, ""), directory.Path);

        Assert.Contains("can't use 'thump.wav': not a WAV file", Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData("left", true, false)]
    [InlineData("right", false, true)]
    [InlineData("both", true, true)]
    public void A_haptic_Effect_can_play_in_one_Grip(string grips, bool left, bool right)
    {
        using var directory = new TemporaryDirectory();
        WriteWav(Path.Combine(directory.Path, "thump.wav"), 48000, channels: 1, Enumerable.Repeat((short)16384, 4800).ToArray());
        var profile = Profiles.Create(
            $$"""
            "shot": {"type":"pulse","grips":"{{grips}}","frequency":160,"amplitude":0.8,"attackMs":2,"releaseMs":40,"durationMs":60},
            "thump": {"type":"sound","grips":"{{grips}}","file":"thump.wav"},
            "hum": {"type":"continuous","grips":"{{grips}}","frequency":100,"amplitude":0.5}
            """,
            """
            {"on":"weaponFired","when":{"weaponClass":"pistol"},"haptic":"shot"},
            {"on":"weaponFired","haptic":"thump"},
            {"on":"vehicleTelemetry","haptic":"hum"}
            """, directory.Path);

        foreach (var gameEvent in new GameEvent[] { new WeaponFired(WeaponClass.Pistol), new WeaponFired(WeaponClass.Rifle), new VehicleTelemetry(1) })
        {
            var (engine, haptics, _) = Start(profile);
            engine.Handle(gameEvent);
            haptics.Pull(milliseconds: 50);

            Assert.Equal(left, haptics.Left.Max() > 0.3f);
            Assert.Equal(right, haptics.Right.Max() > 0.3f);
            Assert.Equal(!left, haptics.Left.All(sample => sample == 0));
            Assert.Equal(!right, haptics.Right.All(sample => sample == 0));
        }
    }

    [Fact]
    public void A_continuous_haptic_moves_to_the_other_Grip_without_clicking()
    {
        var (engine, haptics, _) = Start(Profiles.Create(
            """
            "a": {"type":"continuous","grips":"left","frequency":100,"amplitude":0.5},
            "b": {"type":"continuous","grips":"right","frequency":100,"amplitude":0.5}
            """,
            """
            {"on":"equippedWeapon","when":{"weaponClass":"rifle"},"haptic":"a"},
            {"on":"equippedWeapon","haptic":"b"}
            """));

        engine.Handle(new EquippedWeapon(WeaponClass.Rifle));
        haptics.Pull(milliseconds: 52);
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        haptics.Pull(milliseconds: 100);

        foreach (var grip in new[] { haptics.Left, haptics.Right })
            Assert.True(grip.Zip(grip.Skip(1), (a, b) => Math.Abs(a - b)).Max() < 0.02f);
        Assert.All(haptics.Left.Skip(110 * 48), sample => Assert.Equal(0f, sample));
        Assert.True(haptics.Right.Max() > 0.45f);
    }

    [Fact]
    public void The_first_matching_Link_wins()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Create(
            """ "soft": {"type":"resistance","position":1,"strength":1}, "hard": {"type":"resistance","position":1,"strength":8} """,
            """ {"on":"equippedWeapon","when":{"weaponClass":"pistol"},"rightTrigger":"soft"}, {"on":"equippedWeapon","rightTrigger":"hard"} """));

        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));
        engine.Handle(new EquippedWeapon(WeaponClass.Melee));

        Assert.Equal([new TriggerEffect.Resistance(1, 1), new TriggerEffect.Resistance(1, 8)], controller.TriggerWrites.Select(write => write.Effect));
    }

    [Fact]
    public void Switching_Profile_changes_the_triggers_at_once_without_a_new_Game_Event()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));

        engine.Use(Profiles.Create(""" "soft": {"type":"resistance","position":1,"strength":1} """, """ {"on":"equippedWeapon","leftTrigger":"soft"} """));

        Assert.Equal(
            new HashSet<(Trigger, TriggerEffect)> { (Trigger.Left, new TriggerEffect.Resistance(1, 1)), (Trigger.Right, TriggerEffect.Off) },
            controller.TriggerWrites.Skip(1).ToHashSet());
    }

    [Fact]
    public void Switching_to_a_Profile_that_feels_the_same_writes_nothing()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), Profiles.Gta);
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));

        engine.Use(Profiles.Gta);

        Assert.Single(controller.TriggerWrites);
    }

    private static (EffectEngine, FakeHapticOutput, ManualTime) Start(Profile profile)
    {
        var haptics = new FakeHapticOutput();
        var time = new ManualTime();
        return (new EffectEngine(new FakeController(), haptics, profile, time), haptics, time);
    }

    private static int Cycles(List<float> samples) =>
        samples.Zip(samples.Skip(1)).Count(pair => pair.First <= 0 && pair.Second > 0);

    private static void WriteWav(string path, int sampleRate, short channels, short[] samples)
    {
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + samples.Length * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * 2);
        writer.Write((short)(channels * 2));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples.Length * 2);
        foreach (var sample in samples)
            writer.Write(sample);
    }
}
