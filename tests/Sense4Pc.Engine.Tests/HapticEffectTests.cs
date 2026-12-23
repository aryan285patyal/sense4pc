using Sense4Pc.Contracts;

namespace Sense4Pc.Engine.Tests;

public class HapticEffectTests
{
    [Fact]
    public void Firing_a_pistol_plays_one_short_pulse_in_both_grips()
    {
        var haptics = new FakeHapticOutput();
        var engine = new EffectEngine(new FakeController(), haptics);

        engine.Handle(new WeaponFired(WeaponClass.Pistol));
        haptics.Pull(milliseconds: 100);

        // Pistol: 160 Hz, peak 0.8, 60 ms = 2880 samples.
        Assert.InRange(haptics.Left.Max(), 0.75f, 0.8f);
        Assert.All(haptics.Left.Skip(2880), sample => Assert.Equal(0f, sample));
        Assert.Equal(haptics.Left, haptics.Right);
    }

    [Fact]
    public void A_pulse_fades_in_and_out_instead_of_clicking()
    {
        var haptics = new FakeHapticOutput();
        var engine = new EffectEngine(new FakeController(), haptics);

        engine.Handle(new WeaponFired(WeaponClass.Pistol));
        haptics.Pull(milliseconds: 60);

        // Fade-out takes the last 40 ms, so halfway through it the peaks are near half of 0.8.
        Assert.InRange(PeakBetween(haptics.Left, fromMs: 37, toMs: 43), 0.32f, 0.48f);
        Assert.InRange(PeakBetween(haptics.Left, fromMs: 59, toMs: 60), 0f, 0.03f);
        Assert.InRange(PeakBetween(haptics.Left, fromMs: 0, toMs: 1) / 0.8f, 0f, 0.5f);
    }

    [Theory]
    // Upward zero crossings = whole cycles started after the first: frequency x duration.
    [InlineData(WeaponClass.Pistol, 60, 9)] // 160 Hz x 0.06 s = 9.6
    [InlineData(WeaponClass.Rifle, 50, 6)] // 130 Hz x 0.05 s = 6.5
    [InlineData(WeaponClass.Shotgun, 140, 9)] // 70 Hz x 0.14 s = 9.8
    public void Each_weapon_class_has_its_own_pulse(WeaponClass weaponClass, int durationMs, int cycles)
    {
        var haptics = new FakeHapticOutput();
        var engine = new EffectEngine(new FakeController(), haptics);

        engine.Handle(new WeaponFired(weaponClass));
        haptics.Pull(milliseconds: 300);

        var crossings = haptics.Left.Skip(1).Zip(haptics.Left.Skip(2)).Count(pair => pair.First <= 0 && pair.Second > 0);
        Assert.Equal(cycles, crossings);
        Assert.InRange(haptics.Left.FindLastIndex(sample => sample != 0) / 48.0, durationMs - 1, durationMs);
    }

    [Theory]
    [InlineData(WeaponClass.None)]
    [InlineData(WeaponClass.Melee)]
    public void Weapons_that_do_not_fire_play_nothing(WeaponClass weaponClass)
    {
        var haptics = new FakeHapticOutput();
        var engine = new EffectEngine(new FakeController(), haptics);

        engine.Handle(new WeaponFired(weaponClass));
        haptics.Pull(milliseconds: 100);

        Assert.All(haptics.Left, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void Firing_again_restarts_the_pulse()
    {
        var haptics = new FakeHapticOutput();
        var engine = new EffectEngine(new FakeController(), haptics);

        engine.Handle(new WeaponFired(WeaponClass.Shotgun));
        haptics.Pull(milliseconds: 100);
        engine.Handle(new WeaponFired(WeaponClass.Shotgun));
        haptics.Pull(milliseconds: 200);

        // Second pulse: 140 ms starting at 100 ms.
        Assert.InRange(PeakBetween(haptics.Left, fromMs: 105, toMs: 130), 0.95f, 1f);
        Assert.InRange(haptics.Left.FindLastIndex(sample => sample != 0) / 48.0, 239, 240);
    }

    [Fact]
    public void A_shot_fired_while_the_output_was_gone_is_not_played_when_it_returns()
    {
        var haptics = new FakeHapticOutput();
        var time = new ManualTime();
        var engine = new EffectEngine(new FakeController(), haptics, time);

        engine.Handle(new WeaponFired(WeaponClass.Pistol));
        time.Advance(TimeSpan.FromSeconds(3));
        haptics.Pull(milliseconds: 100);

        Assert.All(haptics.Left, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void A_pulse_cut_off_by_an_unplug_does_not_finish_when_the_output_returns()
    {
        var haptics = new FakeHapticOutput();
        var time = new ManualTime();
        var engine = new EffectEngine(new FakeController(), haptics, time);

        engine.Handle(new WeaponFired(WeaponClass.Shotgun));
        haptics.Pull(milliseconds: 20);
        time.Advance(TimeSpan.FromSeconds(3));
        haptics.Pull(milliseconds: 200);

        Assert.All(haptics.Left.Skip(20 * 48), sample => Assert.Equal(0f, sample));
    }

    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(TimeSpan by) => _ticks += by.Ticks;
    }

    private static float PeakBetween(List<float> samples, int fromMs, int toMs) =>
        samples.GetRange(fromMs * 48, (toMs - fromMs) * 48).Max(Math.Abs);
}
