using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

/// <summary>Profiles for tests.</summary>
internal static class Profiles
{
    public static TriggerEffect.Automatic Rifle { get; } = new(80, 152, 80, 255, 255, 600);

    public static Profile Gta => Profile.BuiltIn("gta-v-enhanced");

    /// <summary>A valid Profile with the given <paramref name="effects"/> and <paramref name="links"/>.</summary>
    public static Profile Create(string effects, string links, string? folder = null)
    {
        var result = Profile.Parse(Json(effects, links), folder ?? AppContext.BaseDirectory);
        Assert.Empty(result.Errors);
        return result.Profile!;
    }

    public static string Json(string effects, string links) =>
        $$"""{"profileVersion":1,"game":"test-game","effects":{{{effects}}},"links":[{{links}}]}""";
}
