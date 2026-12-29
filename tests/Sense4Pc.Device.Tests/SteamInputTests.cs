using Sense4Pc.Device.Linux;

namespace Sense4Pc.Device.Tests;

public sealed class SteamInputTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory().FullName;

    [Theory]
    [InlineData("0", true)]
    [InlineData("1", false)]
    [InlineData("2", false)]
    [InlineData("", false)]
    public void Warns_only_when_GTA_Enhanced_has_an_explicit_disabled_override(string setting, bool expected)
    {
        var config = Directory.CreateDirectory(Path.Combine(_root, "userdata", "123", "config"));
        File.WriteAllText(Path.Combine(config.FullName, "localconfig.vdf"), $$"""
            "UserLocalConfigStore"
            {
                "apps"
                {
                    "271590"
                    {
                        "UseSteamControllerConfig" "0"
                    }
                    "3240220"
                    {
                        "UseSteamControllerConfig" "{{setting}}"
                    }
                }
            }
            """);
        Assert.Equal(expected, SteamInput.IsDisabledForGta(_root));
    }

    [Fact]
    public void Missing_Steam_files_leave_the_setting_unknown()
    {
        Assert.False(SteamInput.IsDisabledForGta(_root));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
