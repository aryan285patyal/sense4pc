namespace Sense4Pc.Engine.Tests;

public class ProfileParsingTests
{
    private const string Click = """ "click": {"type":"weapon","start":4,"end":6,"strength":6} """;
    private const string Shot = """ "shot": {"type":"pulse","frequency":160,"amplitude":0.8,"attackMs":2,"releaseMs":40,"durationMs":60} """;
    private const string Hum = """ "hum": {"type":"continuous","frequency":{"from":"rpm","in":[0,1],"out":[30,120]},"amplitude":0.5} """;
    private const string Equip = """ {"on":"equippedWeapon","when":{"weaponClass":"pistol"},"rightTrigger":"click"} """;

    private static IReadOnlyList<string> Errors(string json) => Profile.Parse(json, AppContext.BaseDirectory).Errors;

    [Fact]
    public void A_valid_Profile_has_no_errors_and_knows_its_game()
    {
        var result = Profile.Parse(Profiles.Json(Click, Equip), AppContext.BaseDirectory);

        Assert.Empty(result.Errors);
        Assert.Equal("test-game", result.Profile!.Game);
    }

    [Theory]
    // JSON Schema: shape, names and ranges
    [InlineData(""" "click": {"type":"weapon","start":4,"end":6,"strength":12} """, Equip, "effects.click.strength", "8")]
    [InlineData(""" "click": {"type":"weapon","start":4,"end":6} """, Equip, "effects.click", "missing strength")]
    [InlineData(""" "click": {"type":"laser"} """, Equip, "effects.click.type", "weapon")]
    [InlineData(""" "click": {"type":"off","strenght":3} """, Equip, "effects.click.strenght", "not a known")]
    [InlineData(Click, """ {"on":"teleported","rightTrigger":"click"} """, "links[0].on", "equippedWeapon")]
    [InlineData(Click, """ {"on":"equippedWeapon","when":{"weaponClass":"bazooka"},"rightTrigger":"click"} """, "links[0].when.weaponClass", "shotgun")]
    [InlineData(Click, """ {"on":"equippedWeapon","when":{"ammo":3},"rightTrigger":"click"} """, "links[0].when.ammo", "not a known")]
    [InlineData(Click, """ {"on":"weaponFired","rightTrigger":"click"} """, "links[0].rightTrigger", "not a known")]
    [InlineData(""" "boom": {"type":"sound","file":"a\u0000.wav"} """, """ {"on":"weaponFired","haptic":"boom"} """, "effects.boom", "can't use")]
    [InlineData(""" "hum": {"type":"continuous","frequency":{"from":"warp","in":[0,1],"out":[30,120]},"amplitude":0.5} """, "", "effects.hum", "'warp'")]
    [InlineData(""" "": {"type":"off"} """, "", "effects", "name")]
    [InlineData(""" "a\nb": {"type":"off"} """, "", "effects", "name")]
    [InlineData(""" "hum": {"type":"continuous","grips":"middle","frequency":50,"amplitude":0.5} """, "", "effects.hum.grips", "left, right, both")]
    // Links between parts of the file
    [InlineData(Click, """ {"on":"equippedWeapon","rightTrigger":"clik"} """, "links[0].rightTrigger", "no Effect named 'clik'")]
    [InlineData(Shot, """ {"on":"equippedWeapon","rightTrigger":"shot"} """, "links[0].rightTrigger", "'shot' is a haptic Effect")]
    [InlineData(Click, """ {"on":"weaponFired","haptic":"click"} """, "links[0].haptic", "'click' is a trigger Effect")]
    [InlineData(Hum, """ {"on":"weaponFired","haptic":"hum"} """, "links[0].haptic", "continuous")]
    [InlineData(Shot, """ {"on":"vehicleTelemetry","haptic":"shot"} """, "links[0].haptic", "continuous")]
    [InlineData(Hum, """ {"on":"equippedWeapon","haptic":"hum"} """, "links[0].haptic", "'rpm'")]
    [InlineData(""" "click": {"type":"weapon","start":6,"end":4,"strength":6} """, Equip, "effects.click", "end must be after start")]
    [InlineData(""" "boom": {"type":"sound","file":"missing.wav"} """, """ {"on":"weaponFired","haptic":"boom"} """, "effects.boom", "missing.wav")]
    [InlineData(""" "boom": {"type":"sound","file":"../secret.wav"} """, """ {"on":"weaponFired","haptic":"boom"} """, "effects.boom", "inside the Profile's folder")]
    public void A_mistake_is_reported_once_saying_where_and_what(string effects, string links, string where, string mentions)
    {
        var error = Assert.Single(Errors(Profiles.Json(effects, links)));

        Assert.StartsWith(where + ":", error);
        Assert.Contains(mentions, error);
    }

    [Fact]
    public void Every_mistake_is_reported_not_just_the_first()
    {
        var errors = Errors(Profiles.Json(
            """ "click": {"type":"weapon","start":4,"end":6,"strength":12}, "hum": {"type":"continuous","frequency":5000,"amplitude":0.5} """,
            Equip));

        Assert.Equal(2, errors.Count);
    }

    [Theory]
    [InlineData("{\n  \"profileVersion\": 1,\n  oops", "line 3")]
    [InlineData("""{"profileVersion":2,"game":"test-game","effects":{},"links":[]}""", "profileVersion")]
    [InlineData("""{"profileVersion":1e999,"game":"g","effects":{},"links":[]}""", "number")]
    [InlineData("""{"profileVersion":1,"game":"g","effects":{"a":{"type":"continuous","frequency":1e40,"amplitude":1}},"links":[]}""", "number")]
    [InlineData("""{"profileVersion":1,"game":"\ud800","effects":{},"links":[]}""", "text")]
    [InlineData("""{"profileVersion":1,"game":"g","effects":{"\ud800":{"type":"off"}},"links":[]}""", "text")]
    [InlineData("[]", "object")]
    [InlineData("", "JSON")]
    public void A_file_that_is_not_a_Profile_is_rejected(string json, string mentions)
    {
        Assert.Contains(mentions, Assert.Single(Errors(json)));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("")]
    public void The_folder_may_end_in_a_slash(string end)
    {
        using var directory = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "thump.wav"), "not a sound");

        var result = Profile.Parse(Profiles.Json(""" "thump": {"type":"sound","file":"thump.wav"} """, ""), directory.Path + end);

        Assert.Contains("not a WAV file", Assert.Single(result.Errors));
    }

    [Fact]
    public void Two_Effects_with_the_same_name_are_rejected()
    {
        Assert.Contains("click", Assert.Single(Errors(Profiles.Json($"{Click}, {Click}", Equip))));
    }

    [Fact]
    public void A_whole_number_may_be_written_with_a_decimal_point()
    {
        Assert.Empty(Errors(Profiles.Json(""" "click": {"type":"weapon","start":4.0,"end":6.0,"strength":6.0} """, Equip)));
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed_because_people_edit_these_by_hand()
    {
        Assert.Empty(Errors("""{"profileVersion":1,"game":"test-game", /* mine */ "effects":{}, "links":[],}"""));
    }
}
