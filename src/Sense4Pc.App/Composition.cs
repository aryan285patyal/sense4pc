using Sense4Pc.Device;
using Sense4Pc.Device.Linux;

namespace Sense4Pc.App;

/// <summary>Picks the Device layer for the current OS (ADR 0006). The only OS switch in the App.</summary>
internal static class Composition
{
    public static IController CreateController()
    {
        if (OperatingSystem.IsLinux())
            return new HidrawController();
        throw new PlatformNotSupportedException("sense-4-pc only supports Linux so far.");
    }
}
