using System.Text.Json.Nodes;
using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public sealed class ProfileDraftTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();
    private readonly ProfileStore _store;

    public ProfileDraftTests() => _store = new ProfileStore(_folder.Path, "gta-v-enhanced");

    public void Dispose()
    {
        _store.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public void First_save_applies_to_the_running_game_and_preserves_the_engine_rumble()
    {
        var controller = new FakeController();
        var engine = new EffectEngine(controller, new FakeHapticOutput(), _store.Current.Profile);
        using var changed = new ManualResetEventSlim();
        _store.Changed += status =>
        {
            engine.Use(status.Profile);
            changed.Set();
        };
        _store.Start();
        engine.Handle(new EquippedWeapon(WeaponClass.Pistol));

        var draft = _store.OpenDraft();
        var rumble = draft.Effects.Single(e => e.Name == "engine");
        Assert.False(rumble.Editable);
        Assert.Null(draft.ChangeEffect("pistol-trigger", "resistance", new JsonObject { ["position"] = 1, ["strength"] = 7 }));
        Assert.True(draft.IsDirty);
        Assert.False(File.Exists(_store.UserProfilePath));
        Assert.Empty(draft.Save());
        Assert.False(draft.IsDirty);
        Assert.True(changed.Wait(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
        Assert.Equal(new TriggerEffect.Resistance(1, 7), controller.TriggerWrites.Last().Effect);
        Assert.False(_store.Current.IsBuiltIn);
        Assert.True(JsonNode.DeepEquals(rumble.Values, _store.OpenDraft().Effects.Single(e => e.Name == "engine").Values));
    }

    [Fact]
    public void Catalog_describes_the_game_events_and_settings()
    {
        Assert.Contains(_store.Game.Id, ProfileStore.SupportedGames);
        Assert.Equal("GTA V Enhanced", _store.Game.DisplayName);
        Assert.True(_store.Game.IsBuiltIn);
        Assert.Null(_store.Game.LastChangedUtc);
        var shotgun = ProfileCatalog.Events.Single(e => e.DisplayName == "Shotgun fired");
        Assert.Equal(("weaponFired", "shotgun", "Weapons", true), (shotgun.On, shotgun.Weapon, shotgun.Group, shotgun.IsMoment));
        Assert.Contains(ProfileCatalog.Events, e => e.On == "vehicleTelemetry" && e.Group == "Vehicles" && !e.IsMoment);
        Assert.Contains(ProfileCatalog.Events, e => e.On == "playerOnFoot" && e.Group == "Other" && !e.IsMoment);
        var start = ProfileCatalog.Settings["weapon"]["start"];
        Assert.Equal(2, start.Minimum);
        Assert.Equal(7, start.Maximum);
        Assert.True(start.Whole);
        Assert.Equal(["left", "right", "both"], ProfileCatalog.Settings["pulse"]["grips"].Choices);
        Assert.Empty(_store.OpenDraft().Save());
        Assert.False(_store.Game.IsBuiltIn);
        Assert.Equal(File.GetLastWriteTimeUtc(_store.UserProfilePath), _store.Game.LastChangedUtc);
    }

    [Fact]
    public void Editing_shared_effects_and_links_keeps_other_parts_and_protects_continuous_assignments()
    {
        var draft = _store.OpenDraft();
        Assert.NotNull(draft.DeleteEffect("engine"));
        Assert.NotNull(draft.RemoveLink(draft.Links.ToList().FindIndex(l => l.Haptic == "engine")));
        Assert.Null(draft.CopyEffect("pistol-trigger", "copy"));
        Assert.Null(draft.AddEffect("off", "off", new JsonObject()));
        var link = new DraftLink("playerOnFoot", LeftTrigger: "copy", RightTrigger: "off");
        Assert.Null(draft.AddLink(link));
        Assert.NotNull(draft.AddLink(link));
        Assert.Null(draft.RenameEffect("copy", "pull"));
        Assert.Equal("pull", draft.Links.Last().LeftTrigger);
        Assert.Null(draft.DeleteEffect("off"));
        Assert.Null(draft.Links.Last().RightTrigger);
        Assert.Null(draft.ChangeLink(draft.Links.Count - 1, link with { LeftTrigger = "pull", RightTrigger = "pull" }));
        Assert.Null(draft.RemoveLink(draft.Links.ToList().FindIndex(l => l.RightTrigger == "pistol-trigger")));
        Assert.Empty(draft.Save());
        using var reloaded = new ProfileStore(_folder.Path, _store.Game.Id);
        Assert.Equal("pull", reloaded.OpenDraft().Links.Last().RightTrigger);
        Assert.DoesNotContain(reloaded.OpenDraft().Links, l => l.RightTrigger == "pistol-trigger");
    }

    [Fact]
    public void An_external_edit_even_with_the_same_timestamp_and_length_blocks_save()
    {
        var draft = _store.OpenDraft();
        Assert.Empty(draft.Save());
        Assert.Null(draft.DeleteEffect("pistol-trigger"));
        var path = _store.UserProfilePath;
        var stamp = File.GetLastWriteTimeUtc(path);
        var external = File.ReadAllText(path).Replace("pistol-shot", "pistol-fire");
        File.WriteAllText(path, external);
        File.SetLastWriteTimeUtc(path, stamp);

        Assert.True(draft.HasConflict);
        Assert.NotEmpty(draft.Save());
        Assert.True(draft.IsDirty);
        Assert.Equal(external, File.ReadAllText(path));
        Assert.Contains(_store.OpenDraft().Effects, e => e.Name == "pistol-fire");
    }

    [Fact]
    public void Failed_saves_preserve_the_previous_file_and_allow_retry()
    {
        var draft = _store.OpenDraft();
        Assert.Empty(draft.Save());
        var old = File.ReadAllText(_store.UserProfilePath);
        Assert.Null(draft.ChangeEffect("pistol-trigger", "resistance", new JsonObject { ["position"] = 0, ["strength"] = 99 }));
        Assert.Contains("strength", Assert.Single(draft.Save()));
        Assert.Equal(old, File.ReadAllText(_store.UserProfilePath));
        Assert.True(draft.IsDirty);

        Assert.Null(draft.ChangeEffect("pistol-trigger", "off", new JsonObject()));
        var schema = Path.Combine(_folder.Path, "profile.schema.json");
        File.Delete(schema);
        Directory.CreateDirectory(schema);
        Assert.NotEmpty(draft.Save());
        Assert.Equal(old, File.ReadAllText(_store.UserProfilePath));
        Directory.Delete(schema);
        Assert.Empty(draft.Save());
        Assert.False(draft.HasConflict);
    }

    [Fact]
    public void Reset_removes_only_saved_sounds_and_restores_the_builtin()
    {
        var path = Path.Combine(_folder.Path, "shot.wav");
        File.WriteAllBytes(path, Convert.FromHexString("524946462600000057415645666D7420100000000100010080BB0000007701000200100064617461020000000100"));
        var unrelated = Path.Combine(_folder.Path, "other.wav");
        File.Copy(path, unrelated);
        var draft = _store.OpenDraft();
        Assert.Null(draft.AddEffect("shot", "sound", new JsonObject { ["file"] = "shot.wav", ["grips"] = "left" }));
        Assert.Empty(draft.Save());
        Assert.Null(draft.DeleteEffect("shot"));
        Assert.Empty(draft.ResetToBuiltIn());
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(unrelated));
        Assert.False(File.Exists(_store.UserProfilePath));
        Assert.True(_store.Game.IsBuiltIn);
        Assert.False(draft.IsDirty);
        Assert.False(draft.HasConflict);
        Assert.DoesNotContain(draft.Effects, e => e.Name == "shot");
    }

    [Fact]
    public void Invalid_numeric_input_returns_an_error_instead_of_throwing()
    {
        var draft = _store.OpenDraft();
        Assert.Null(draft.ChangeEffect("pistol-trigger", "resistance", new JsonObject { ["position"] = 0, ["strength"] = double.NaN }));
        Assert.NotEmpty(draft.Save());
        Assert.True(draft.IsDirty);
        Assert.False(File.Exists(_store.UserProfilePath));
    }

    [Fact]
    public void Reset_still_works_when_a_saved_sound_has_disappeared()
    {
        var path = Path.Combine(_folder.Path, "shot.wav");
        File.WriteAllBytes(path, Convert.FromHexString("524946462600000057415645666D7420100000000100010080BB0000007701000200100064617461020000000100"));
        var draft = _store.OpenDraft();
        Assert.Null(draft.AddEffect("shot", "sound", new JsonObject { ["file"] = "shot.wav" }));
        Assert.Empty(draft.Save());
        File.Delete(path);
        Assert.Empty(draft.ResetToBuiltIn());
        Assert.False(File.Exists(_store.UserProfilePath));
    }

    [Fact]
    public void A_schema_symlink_cannot_overwrite_the_user_profile()
    {
        var draft = _store.OpenDraft();
        Assert.Empty(draft.Save());
        var schema = Path.Combine(_folder.Path, "profile.schema.json");
        File.Delete(schema);
        File.CreateSymbolicLink(schema, _store.UserProfilePath);
        Assert.Null(draft.DeleteEffect("pistol-shot"));
        Assert.Empty(draft.Save());
        Assert.DoesNotContain(_store.OpenDraft().Effects, e => e.Name == "pistol-shot");
        Assert.Null(new FileInfo(schema).LinkTarget);
    }
}
