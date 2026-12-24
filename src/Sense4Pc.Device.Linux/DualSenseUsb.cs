using System.Globalization;

namespace Sense4Pc.Device.Linux;

/// <summary>The USB IDs of the controllers sense-4-pc supports. hidraw and ALSA both report them as hex text.</summary>
internal static class DualSenseUsb
{
    private const int SonyVendor = 0x054C;
    private static readonly int[] Products = [0x0CE6, 0x0DF2]; // DualSense, DualSense Edge

    public static bool IsDualSense(string vendor, string product) =>
        TryParse(vendor, out var vendorId) && vendorId == SonyVendor
        && TryParse(product, out var productId) && Products.Contains(productId);

    private static bool TryParse(string hex, out int value) =>
        int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
}
