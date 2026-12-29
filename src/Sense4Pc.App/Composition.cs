using Sense4Pc.Device;
using Sense4Pc.Device.Linux;

namespace Sense4Pc.App;

/// <summary>Picks the Device layer for the current OS (ADR 0006). The only OS-specific code in the App.</summary>
internal static class Composition
{
    public static bool IsSteamInputDisabledForGta()
    {
        if (!OperatingSystem.IsLinux())
            return false;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var steam = Path.Combine(home, ".steam", "steam");
        if (!Directory.Exists(steam))
            steam = Path.Combine(home, ".local", "share", "Steam");
        return SteamInput.IsDisabledForGta(steam);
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
