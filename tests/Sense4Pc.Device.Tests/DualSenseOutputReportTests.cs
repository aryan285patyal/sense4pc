namespace Sense4Pc.Device.Tests;

public class DualSenseOutputReportTests
{
    private static byte[] Expected(byte flag0, int offset, params byte[] effect)
    {
        var report = new byte[48];
        report[0] = 0x02;
        report[1] = flag0;
        effect.CopyTo(report, offset);
        return report;
    }

    [Fact]
    public void A_lightbar_write_only_enables_the_lightbar_and_sets_RGB()
    {
        var expected = Expected(0, 45, 0x12, 0x34, 0x56);
        expected[2] = 0x04;
        Assert.Equal(expected, DualSenseOutputReport.UsbLightbar(new LightbarColor(0x12, 0x34, 0x56)));
    }

    [Fact]
    public void Off_on_the_right_trigger()
    {
        var report = DualSenseOutputReport.UsbTrigger(Trigger.Right, TriggerEffect.Off);

        Assert.Equal(Expected(0x04, 11, 0x05), report);
    }

    [Fact]
    public void Full_strength_resistance_from_the_top_on_the_right_trigger()
    {
        var report = DualSenseOutputReport.UsbTrigger(Trigger.Right, new TriggerEffect.Resistance(Position: 0, Strength: 8));

        Assert.Equal(Expected(0x04, 11, 0x21, 0xFF, 0x03, 0xFF, 0xFF, 0xFF, 0x3F), report);
    }

    [Fact]
    public void Lightest_resistance_from_halfway_on_the_left_trigger()
    {
        var report = DualSenseOutputReport.UsbTrigger(Trigger.Left, new TriggerEffect.Resistance(Position: 5, Strength: 1));

        Assert.Equal(Expected(0x08, 22, 0x21, 0xE0, 0x03, 0x00, 0x00, 0x00, 0x00), report);
    }

    [Fact]
    public void Weapon_click_on_the_right_trigger()
    {
        var report = DualSenseOutputReport.UsbTrigger(Trigger.Right, new TriggerEffect.Weapon(Start: 2, End: 5, Strength: 8));

        Assert.Equal(Expected(0x04, 11, 0x25, 0x24, 0x00, 0x07), report);
    }

    [Theory]
    [InlineData(10, 4)]
    [InlineData(-1, 4)]
    [InlineData(0, 0)]
    [InlineData(0, 9)]
    public void Resistance_outside_the_trigger_range_is_rejected(int position, int strength)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TriggerEffect.Resistance(position, strength));
    }

    [Theory]
    [InlineData(1, 5, 4)]
    [InlineData(5, 5, 4)]
    [InlineData(2, 9, 4)]
    [InlineData(2, 5, 0)]
    public void Weapon_outside_the_trigger_range_is_rejected(int start, int end, int strength)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TriggerEffect.Weapon(start, end, strength));
    }
}
