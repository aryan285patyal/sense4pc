using Sense4Pc.Device;
using Sense4Pc.Device.Linux;

namespace Sense4Pc.App;

/// <summary>Picks the Device layer for the current OS (ADR 0006). The only OS-specific code in the App.</summary>
internal static class Composition
{
    public static string? GtaSteamInputWarning()
    {
        if (!OperatingSystem.IsLinux())
            return null;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var steam = Path.Combine(home, ".steam", "steam");
        if (!Directory.Exists(steam))
            steam = Path.Combine(home, ".local", "share", "Steam");
        return SteamInput.ReadGtaOverride(steam) switch
        {
            SteamInputOverride.Disabled => "Steam Input is disabled for GTA V Enhanced. Enable it in Steam → Properties → Controller so GTA doesn't override trigger Effects.",
            SteamInputOverride.Default => "GTA V Enhanced uses the default Steam Input setting. Check Steam → Properties → Controller and enable Steam Input if needed.",
            _ => null,
        };
    }

    public static IController CreateController()
    {
        if (OperatingSystem.IsLinux())
            return new HidrawController();
        throw Unsupported();
    }

    public static IHapticOutput CreateHapticOutput()
    {
        if (OperatingSystem.IsLinux())
            return new LinuxHapticOutput();
        throw Unsupported();
    }

    private static PlatformNotSupportedException Unsupported() =>
        new PlatformNotSupportedException("sense-4-pc only supports Linux so far.");
}
