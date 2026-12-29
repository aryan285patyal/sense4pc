using System.Diagnostics;
using System.Text;

namespace Sense4Pc.Contracts.Tests;

public class GtaAdapterTests
{
    [Fact]
    public void Sends_the_first_player_State_and_changes_on_the_next_frame()
    {
        var frames = Report("0 foot", "1 vehicle", "2 foot", "3 foot");

        Assert.Equal([new PlayerOnFoot(), new EquippedWeapon(WeaponClass.None), new WantedLevel(0)], frames[0]);
        Assert.Equal([new PlayerInVehicle()], frames[1]);
        Assert.Equal([new PlayerOnFoot()], frames[2]);
        Assert.Empty(frames[3]);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(144)]
    public void Repeats_unchanged_States_ten_times_per_second(int fps)
    {
        var samples = Enumerable.Range(0, fps * 10).Select(frame => $"{frame * 1000 / fps} foot");
        Assert.Equal(100, Report(samples.ToArray()).Count(frame => frame.Length == 3));
    }

    [Fact]
    public void Skips_missed_repeats_after_a_pause()
    {
        var frames = Report("0 foot", "5000 foot", "5001 foot", "5100 foot");

        Assert.Equal(3, frames[1].Length);
        Assert.Empty(frames[2]);
        Assert.Equal(3, frames[3].Length);
    }

    [Fact]
    public void Stays_quiet_outside_story_mode_and_reports_on_return()
    {
        var frames = Report("0 foot", "1 outside", "1000 outside", "1001 vehicle");

        Assert.Empty(frames[1]);
        Assert.Empty(frames[2]);
        Assert.Equal([new PlayerInVehicle(), new EquippedWeapon(WeaponClass.None), new WantedLevel(0)], frames[3]);
    }

    [Fact]
    public void Sends_only_a_changed_weapon_class_between_repeats()
    {
        var frames = Report("0 foot 416676503", "1 foot 690389602", "2 foot 860033945", "100 foot 860033945");

        Assert.Equal([new PlayerOnFoot(), new EquippedWeapon(WeaponClass.Pistol), new WantedLevel(0)], frames[0]);
        Assert.Empty(frames[1]);
        Assert.Equal([new EquippedWeapon(WeaponClass.Shotgun)], frames[2]);
        Assert.Equal([new PlayerOnFoot(), new EquippedWeapon(WeaponClass.Shotgun), new WantedLevel(0)], frames[3]);
    }

    [Fact]
    public void Wanted_level_changes_immediately_and_repeats_with_the_other_States()
    {
        var frames = Report("0 vehicle 0 0", "1 vehicle 0 5", "2 vehicle 0 5", "3 outside 0 2", "100 vehicle 0 5");
        Assert.Equal([new WantedLevel(5)], frames[1]);
        Assert.Empty(frames[2]);
        Assert.Empty(frames[3]);
        Assert.Equal([new PlayerInVehicle(), new EquippedWeapon(WeaponClass.None), new WantedLevel(5)], frames[4]);
    }

    [Theory]
    [InlineData("GROUP_UNARMED", WeaponClass.None)]
    [InlineData("GROUP_MELEE", WeaponClass.Melee)]
    [InlineData("GROUP_PISTOL", WeaponClass.Pistol)]
    [InlineData("GROUP_STUNGUN", WeaponClass.Pistol)]
    [InlineData("GROUP_SMG", WeaponClass.Rifle)]
    [InlineData("GROUP_RIFLE", WeaponClass.Rifle)]
    [InlineData("GROUP_MG", WeaponClass.Rifle)]
    [InlineData("GROUP_SNIPER", WeaponClass.Rifle)]
    [InlineData("GROUP_SHOTGUN", WeaponClass.Shotgun)]
    [InlineData("GROUP_HEAVY", WeaponClass.Heavy)]
    [InlineData("GROUP_THROWN", WeaponClass.None)]
    [InlineData("GROUP_PETROLCAN", WeaponClass.None)]
    public void Reports_the_class_of_each_GTA_weapon_group(string group, WeaponClass expected)
    {
        var frames = Report($"0 foot {Joaat(group)}");
        Assert.Equal([new PlayerOnFoot(), new EquippedWeapon(expected), new WantedLevel(0)], frames[0]);
    }

    // GTA hashes the lower-case group name. Check the adapter's constants against those names.
    private static uint Joaat(string name)
    {
        uint hash = 0;
        foreach (var b in Encoding.ASCII.GetBytes(name.ToLowerInvariant()))
        {
            hash += b;
            hash += hash << 10;
            hash ^= hash >> 6;
        }
        hash += hash << 3;
        hash ^= hash >> 11;
        return hash + (hash << 15);
    }

    private static State[][] Report(params string[] samples)
    {
        using var reporter = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "gta-frames"))
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;

        var frames = new State[samples.Length][];
        for (var i = 0; i < samples.Length; i++)
        {
            reporter.StandardInput.WriteLine(samples[i]);
            var packets = reporter.StandardOutput.ReadLine()!.Split('\t', StringSplitOptions.RemoveEmptyEntries);
            frames[i] = packets.Select(packet =>
            {
                var result = GameEventCodec.Decode(Encoding.UTF8.GetBytes(packet));
                Assert.True(result.IsSuccess, result.Error);
                return Assert.IsAssignableFrom<State>(result.GameEvent);
            }).ToArray();
        }
        reporter.StandardInput.Close();
        reporter.WaitForExit();
        Assert.Equal(0, reporter.ExitCode);
        return frames;
    }
}
