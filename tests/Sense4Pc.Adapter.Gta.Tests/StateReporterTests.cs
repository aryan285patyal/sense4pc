using System.Text;
using Sense4Pc.Contracts;

namespace Sense4Pc.Adapter.Gta.Tests;

public class StateReporterTests
{
    private readonly FakeGame _game = new();
    private readonly List<State> _sent = [];
    private readonly StateReporter _reporter;

    public StateReporterTests() => _reporter = new StateReporter(_game, _sent.Add);

    private List<State> SentAt(int milliseconds)
    {
        _sent.Clear();
        _reporter.Tick(TimeSpan.FromMilliseconds(milliseconds));
        return [.. _sent];
    }

    [Fact]
    public void Sends_every_State_on_the_first_tick()
    {
        _game.WeaponGroup = Joaat("GROUP_PISTOL");

        Assert.Equal([new PlayerOnFoot(), new EquippedWeapon(WeaponClass.Pistol)], SentAt(0));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(144)]
    public void Repeats_unchanged_States_ten_times_a_second_whatever_the_frame_rate(int framesPerSecond)
    {
        var framesThatSent = Enumerable.Range(0, framesPerSecond * 10).Count(frame => SentAt(frame * 1000 / framesPerSecond).Count == 2);

        Assert.InRange(framesThatSent, 99, 101);
    }

    [Fact]
    public void Does_not_send_a_burst_to_catch_up_after_the_game_froze()
    {
        SentAt(0);

        Assert.Equal(2, SentAt(5000).Count);
        Assert.Empty(SentAt(5001));
    }

    [Fact]
    public void Sends_only_the_State_that_changed_right_away()
    {
        SentAt(0);

        _game.InVehicle = true;
        Assert.Equal([new PlayerInVehicle()], SentAt(1));
        _game.WeaponGroup = Joaat("GROUP_SHOTGUN");
        Assert.Equal([new EquippedWeapon(WeaponClass.Shotgun)], SentAt(2));
        _game.InVehicle = false;
        Assert.Equal([new PlayerOnFoot()], SentAt(3));
        Assert.Empty(SentAt(4));
    }

    [Fact]
    public void Outside_story_mode_it_sends_nothing_and_reads_nothing_else_from_the_game()
    {
        SentAt(0);

        _game.InStoryMode = false;
        for (var ms = 1; ms < 1000; ms++)
            Assert.Empty(SentAt(ms));

        _game.InStoryMode = true;
        Assert.Equal(2, SentAt(1000).Count);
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
        _game.WeaponGroup = Joaat(group);

        Assert.Contains(new EquippedWeapon(expected), SentAt(0));
    }

    /// <summary>The hash GTA uses for names, so these tests check the adapter's constants against the real names.</summary>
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

    private sealed class FakeGame : IGtaGame
    {
        private bool _inVehicle;
        private uint _weaponGroup = Joaat("GROUP_UNARMED");

        public bool InStoryMode { get; set; } = true;
        public bool InVehicle { get => InStoryMode ? _inVehicle : throw Quiet(); set => _inVehicle = value; }
        public uint WeaponGroup { get => InStoryMode ? _weaponGroup : throw Quiet(); set => _weaponGroup = value; }

        private static InvalidOperationException Quiet() => new("The adapter must not observe the game outside story mode.");
    }
}
