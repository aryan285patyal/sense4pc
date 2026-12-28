namespace Sense4Pc.Device;

/// <summary>One USB sample, from released (0) to fully pulled (255).</summary>
public readonly record struct TriggerPositions(byte Left, byte Right)
{
    public byte For(Trigger trigger) => trigger == Trigger.Left ? Left : Right;
}

public static class DualSenseInputReport
{
    public const int UsbLength = 64;

    public static TriggerPositions? ReadPositions(ReadOnlySpan<byte> report) =>
        report.Length == UsbLength && report[0] == 0x01 ? new TriggerPositions(report[5], report[6]) : null;
}
