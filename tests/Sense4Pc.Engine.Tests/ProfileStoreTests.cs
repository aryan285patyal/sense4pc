using System.Text.Json.Nodes;
using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    private const string Game = "gta-v-enhanced";
    private readonly TemporaryDirectory _directory = new();
    private readonly string _folder;
    private readonly string _file;

    public ProfileStoreTests()
    {
        _folder = Path.Combine(_directory.Path, "profiles");
        _file = Path.Combine(_folder, $"{Game}.json");
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Without_a_User_Profile_the_Built_in_one_is_used()
    {
        using var store = Open();

        Assert.True(store.Current.IsBuiltIn);
        Assert.Empty(store.Current.Errors);
        Assert.Equal(new TriggerEffect.Weapon(4, 6, 6), PistolTrigger(store));
    }

    [Fact]
    public void A_User_Profile_replaces_the_Built_in_one()
    {
        Save(Resistance(5));
        using var store = Open();

        Assert.False(store.Current.IsBuiltIn);
        Assert.Equal(new TriggerEffect.Resistance(1, 5), PistolTrigger(store));
    }

    [Fact]
    public void Saving_reloads_within_a_second()
    {
        Save(Resistance(5));
        using var store = Open();

        var changed = NextChange(store, () => Save(Resistance(7)));

        Assert.False(changed.IsBuiltIn);
        Assert.Equal(new TriggerEffect.Resistance(1, 7), PistolTrigger(store));
    }

    [Fact]
    public void Editors_that_save_by_replacing_the_file_work_too()
    {
        Save(Resistance(5));
        using var store = Open();

        NextChange(store, () =>
        {
            var temporary = Path.Combine(_folder, ".goutputstream-X1");
            File.WriteAllText(temporary, Resistance(7));
            File.Move(temporary, _file, overwrite: true);
        });

        Assert.Equal(new TriggerEffect.Resistance(1, 7), PistolTrigger(store));
    }

    [Fact]
    public void A_broken_save_keeps_the_previous_Profile_and_says_why_until_it_is_fixed()
    {
        Save(Resistance(5));
        using var store = Open();

        var broken = NextChange(store, () => Save(Resistance(99)));
        Assert.Contains("effects.pull.strength", Assert.Single(broken.Errors));
        Assert.False(broken.IsBuiltIn);
        Assert.Equal(new TriggerEffect.Resistance(1, 5), PistolTrigger(store));

        var fixedAgain = NextChange(store, () => Save(Resistance(6)));
        Assert.Empty(fixedAgain.Errors);
        Assert.Equal(new TriggerEffect.Resistance(1, 6), PistolTrigger(store));
    }

    [Fact]
    public void A_User_Profile_broken_from_the_start_leaves_the_Built_in_one_active()
    {
        Save("{");
        using var store = Open();

        Assert.True(store.Current.IsBuiltIn);
        Assert.Single(store.Current.Errors);
        Assert.Equal(new TriggerEffect.Weapon(4, 6, 6), PistolTrigger(store));
    }

    [Fact]
    public void Deleting_the_User_Profile_brings_the_Built_in_one_back()
    {
        Save(Resistance(5));
        using var store = Open();

        Assert.True(NextChange(store, () => File.Delete(_file)).IsBuiltIn);
    }

    [Fact]
    public void A_User_Profile_for_another_game_is_refused()
    {
        Save(Resistance(5).Replace(Game, "other-game"));
        using var store = Open();

        Assert.Contains("game: ", Assert.Single(store.Current.Errors));
        Assert.True(store.Current.IsBuiltIn);
    }

    [Fact]
    public void Customize_copies_the_Built_in_Profile_with_its_schema_ready_to_edit()
    {
        using var store = Open();

        var changed = NextChange(store, () => Assert.Equal(_file, store.Customize()));

        Assert.False(changed.IsBuiltIn);
        Assert.Empty(changed.Errors);
        Assert.Equal(new TriggerEffect.Weapon(4, 6, 6), PistolTrigger(store));
        Assert.Equal("./profile.schema.json", (string?)JsonNode.Parse(File.ReadAllText(_file))!["$schema"]);
        Assert.NotNull(JsonNode.Parse(File.ReadAllText(Path.Combine(_folder, "profile.schema.json"))));
    }

    [Fact]
    public void Starting_brings_an_outdated_schema_file_up_to_date()
    {
        var schema = Path.Combine(_folder, "profile.schema.json");
        Save(Resistance(5));
        File.WriteAllText(schema, "from an older version");

        using var store = Open();

        Assert.Equal(ProfileSchema.Json, File.ReadAllText(schema));
    }

    [Fact]
    public void Customize_never_overwrites_the_users_own_Profile()
    {
        Save(Resistance(5));
        using var store = Open();

        store.Customize();

        Assert.Equal(Resistance(5), File.ReadAllText(_file));
    }

    [Fact]
    public void Customize_works_after_the_folder_was_deleted()
    {
        using var store = Open();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);

        NextChange(store, () => store.Customize());
        NextChange(store, () => Save(Resistance(7)));

        Assert.Equal(new TriggerEffect.Resistance(1, 7), PistolTrigger(store));
    }

    [Fact]
    public void A_folder_that_cannot_be_used_leaves_the_Built_in_Profile_working()
    {
        File.WriteAllText(_folder, "a file where the folder should be");
        using var store = Open();

        Assert.True(store.Current.IsBuiltIn);
        Assert.Contains(_folder, Assert.Single(store.Current.Errors));
    }

    [Fact]
    public void A_User_Profile_that_is_a_link_reloads_when_its_target_is_saved()
    {
        var target = Path.Combine(_directory.Path, "dotfiles.json");
        File.WriteAllText(target, Resistance(5));
        Directory.CreateDirectory(_folder);
        File.CreateSymbolicLink(_file, target);
        using var store = Open();

        NextChange(store, () => File.WriteAllText(target, Resistance(7)));

        Assert.Equal(new TriggerEffect.Resistance(1, 7), PistolTrigger(store));
    }

    [Fact]
    public void A_folder_deleted_and_made_again_by_hand_still_reloads()
    {
        Save(Resistance(5));
        using var store = Open();

        Assert.True(NextChange(store, () => Directory.Delete(_folder, recursive: true)).IsBuiltIn);
        NextChange(store, () => Save(Resistance(7)));

        Assert.Equal(new TriggerEffect.Resistance(1, 7), PistolTrigger(store));
    }

    [Fact]
    public void Saving_a_Sound_reloads_the_Profile_that_uses_it()
    {
        Save(Resistance(5).Replace("\"effects\":{", """ "effects":{"boom":{"type":"sound","file":"boom.wav"},"""));
        using var store = Open();
        Assert.Contains("no such file", Assert.Single(store.Current.Errors));

        var changed = NextChange(store, () => File.WriteAllText(Path.Combine(_folder, "boom.wav"), "not a sound"));

        Assert.Contains("not a WAV file", Assert.Single(changed.Errors));
    }

    private ProfileStore Open()
    {
        var store = new ProfileStore(_folder, Game);
        store.Start();
        return store;
    }

    private static ProfileStatus NextChange(ProfileStore store, Action act)
    {
        using var changed = new ManualResetEventSlim();
        ProfileStatus? status = null;
        void OnChanged(ProfileStatus s) { status = s; changed.Set(); }
        store.Changed += OnChanged;
        try
        {
            act();
            Assert.True(changed.Wait(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken), "not reloaded within a second");
            return status!;
        }
        finally
        {
            store.Changed -= OnChanged;
        }
    }

    private static TriggerEffect PistolTrigger(ProfileStore store)
    {
        var controller = new FakeController();
        new EffectEngine(controller, new FakeHapticOutput(), store.Current.Profile).Handle(new EquippedWeapon(WeaponClass.Pistol));
        return Assert.Single(controller.TriggerWrites).Effect;
    }

    private void Save(string json)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_file, json);
    }

    private static string Resistance(int strength) =>
        Profiles.Json($$""" "pull": {"type":"resistance","position":1,"strength":{{strength}}} """, """ {"on":"equippedWeapon","rightTrigger":"pull"} """)
            .Replace("test-game", Game);
}
