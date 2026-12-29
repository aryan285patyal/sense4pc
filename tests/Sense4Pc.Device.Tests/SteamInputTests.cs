using Sense4Pc.Device.Linux;

namespace Sense4Pc.Device.Tests;

public sealed class SteamInputTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory().FullName;

    [Theory]
    [InlineData("0", SteamInputOverride.Disabled)]
    [InlineData("1", SteamInputOverride.Default)]
    [InlineData("2", SteamInputOverride.Enabled)]
    [InlineData("", SteamInputOverride.Default)]
    public void Reads_only_the_GTA_Enhanced_override(string setting, SteamInputOverride expected)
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
        Assert.Equal(expected, SteamInput.ReadGtaOverride(_root));
    }

    [Fact]
    public void Missing_Steam_files_leave_the_setting_unknown()
    {
        Assert.Equal(SteamInputOverride.Unknown, SteamInput.ReadGtaOverride(_root));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
