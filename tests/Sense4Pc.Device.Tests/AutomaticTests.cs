namespace Sense4Pc.Device.Tests;

public sealed class AutomaticTests
{
    [Fact]
    public void Only_a_complete_usb_input_report_supplies_both_positions()
    {
        var report = new byte[64];
        report[0] = 1;
        report[5] = 37;
        report[6] = 219;
        Assert.Equal(new TriggerPositions(37, 219), DualSenseInputReport.ReadPositions(report));
        Assert.Null(DualSenseInputReport.ReadPositions(report[..7]));
        report[0] = 0x31;
        Assert.Null(DualSenseInputReport.ReadPositions(report));
    }

    [Fact]
    public void Vibration_must_cover_the_travel_back_to_the_end_of_the_hard_point()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new TriggerEffect.Automatic(40, 100, 200, 255, 255, 600));
        Assert.Equal("tickStart", error.ParamName);
        Assert.Contains("end", error.Message);
        var automatic = new TriggerEffect.Automatic(40, 100, 100, 255, 255, 600);
        Assert.Equal(automatic.Ticks, automatic.At(109, automatic.HardPoint));
        Assert.Equal(automatic.Ticks, automatic.At(101, automatic.Ticks));
    }

    [Fact]
    public void Reference_modes_use_the_exact_rifle_bytes_and_only_the_selected_trigger()
    {
        var automatic = new TriggerEffect.Automatic(80, 152, 80, 255, 255, 600);
        var hard = DualSenseOutputReport.UsbTrigger(Trigger.Right, automatic.HardPoint);
        var ticks = DualSenseOutputReport.UsbTrigger(Trigger.Left, automatic.Ticks);
        Assert.Equal([2, 4], hard[..2]);
        Assert.Equal([2, 80, 152, 255], hard[11..15]);
        Assert.Equal([2, 8], ticks[..2]);
        Assert.Equal([6, 10, 255, 80], ticks[22..26]);
        Assert.All(hard[15..], value => Assert.Equal(0, value));
        Assert.All(ticks[2..22], value => Assert.Equal(0, value));
        Assert.All(ticks[26..], value => Assert.Equal(0, value));
    }
}
