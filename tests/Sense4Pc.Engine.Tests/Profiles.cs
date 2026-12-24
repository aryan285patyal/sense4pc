namespace Sense4Pc.Engine.Tests;

/// <summary>Profiles for tests.</summary>
internal static class Profiles
{
    public static Profile Gta => Profile.BuiltIn("gta-v-enhanced");

    /// <summary>A valid Profile with the given <paramref name="effects"/> and <paramref name="rules"/>.</summary>
    public static Profile Create(string effects, string rules, string? folder = null)
    {
        var result = Profile.Parse(Json(effects, rules), folder ?? AppContext.BaseDirectory);
        Assert.Empty(result.Errors);
        return result.Profile!;
    }

    public static string Json(string effects, string rules) =>
        $$"""{"profileVersion":1,"game":"test-game","effects":{{{effects}}},"rules":[{{rules}}]}""";
}
