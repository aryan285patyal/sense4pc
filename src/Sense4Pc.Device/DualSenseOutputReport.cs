using System.Buffers.Binary;

namespace Sense4Pc.Device;

/// <summary>
/// Builds DualSense HID output reports. The bytes are the controller's own protocol, so they are
/// the same on every OS; only how they are written differs.
/// </summary>
/// <remarks>
/// USB output report 0x02, 48 bytes. Byte 1 holds the "valid" flags that tell the controller which
/// fields to apply, so a report that sets only a trigger leaves rumble, lights and audio alone (ADR 0001).
/// Right trigger effect: bytes 11–21. Left trigger effect: bytes 22–32.
/// </remarks>
public static class DualSenseOutputReport
{
    public const int UsbLength = 48;
    private const byte UsbReportId = 0x02;
    private const byte RightTriggerValid = 0x04;
    private const byte LeftTriggerValid = 0x08;
    private const byte LightbarValid = 0x04;
    private const int RightTriggerOffset = 11;
    private const int LeftTriggerOffset = 22;
    private const int TriggerEffectLength = 11;

    private const byte ModeOff = 0x05;
    private const byte ModeFeedback = 0x21; // the firmware calls constant resistance "feedback"
    private const byte ModeWeapon = 0x25;

    public static byte[] UsbLightbar(LightbarColor color)
    {
        var report = new byte[UsbLength];
        report[0] = UsbReportId;
        report[2] = LightbarValid;
        report[45] = color.Red;
        report[46] = color.Green;
        report[47] = color.Blue;
        return report;
    }

    public static byte[] UsbTrigger(Trigger trigger, TriggerEffect effect)
    {
        var report = new byte[UsbLength];
        report[0] = UsbReportId;
        report[1] = trigger == Trigger.Right ? RightTriggerValid : LeftTriggerValid;
        var offset = trigger == Trigger.Right ? RightTriggerOffset : LeftTriggerOffset;
        WriteEffect(effect, report.AsSpan(offset, TriggerEffectLength));
        return report;
    }

    private static void WriteEffect(TriggerEffect effect, Span<byte> target)
    {
        switch (effect)
        {
            case TriggerEffect.Automatic automatic:
                WriteEffect(automatic.HardPoint, target);
                break;
            case TriggerEffect.RawWeapon hard:
                target[0] = 0x02;
                target[1] = hard.Start;
                target[2] = hard.End;
                target[3] = hard.Strength;
                break;
            case TriggerEffect.RawVibration ticks:
                target[0] = 0x06;
                target[1] = ticks.Hertz;
                target[2] = ticks.Strength;
                target[3] = ticks.Start;
                break;
            case TriggerEffect.Resistance resistance:
            {
                // Each zone from Position onward is active, with a 3-bit strength per zone.
                uint activeZones = 0, forceZones = 0;
                var force = (uint)(resistance.Strength - 1);
                for (var zone = resistance.Position; zone < 10; zone++)
                {
                    activeZones |= 1u << zone;
                    forceZones |= force << (3 * zone);
                }
                target[0] = ModeFeedback;
                BinaryPrimitives.WriteUInt16LittleEndian(target[1..], (ushort)activeZones);
                BinaryPrimitives.WriteUInt32LittleEndian(target[3..], forceZones);
                break;
            }
            case TriggerEffect.Weapon weapon:
            {
                var zones = (ushort)((1 << weapon.Start) | (1 << weapon.End));
                target[0] = ModeWeapon;
                BinaryPrimitives.WriteUInt16LittleEndian(target[1..], zones);
                target[3] = (byte)(weapon.Strength - 1);
                break;
            }
            default:
                target[0] = ModeOff;
                break;
        }
    }
}
