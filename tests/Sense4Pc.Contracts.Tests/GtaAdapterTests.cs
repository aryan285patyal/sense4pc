using System.Diagnostics;
using System.Text;

namespace Sense4Pc.Contracts.Tests;

public class GtaAdapterTests
{
    [Fact]
    public void Sends_the_first_player_State_and_changes_on_the_next_frame()
    {
        var frames = Report("0 foot", "1 vehicle", "2 foot", "3 foot");

        Assert.Equal([new PlayerOnFoot()], frames[0]);
        Assert.Equal([new PlayerInVehicle()], frames[1]);
        Assert.Equal([new PlayerOnFoot()], frames[2]);
        Assert.Empty(frames[3]);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(144)]
    public void Repeats_unchanged_States_ten_times_per_second(int fps)
    {
        var samples = Enumerable.Range(0, fps * 10).Select(frame => $"{frame * 1000 / fps} foot");
        Assert.Equal(100, Report(samples.ToArray()).Count(frame => frame.Length > 0));
    }

    [Fact]
    public void Skips_missed_repeats_after_a_pause()
    {
        var frames = Report("0 foot", "5000 foot", "5001 foot", "5100 foot");

        Assert.Single(frames[1]);
        Assert.Empty(frames[2]);
        Assert.Single(frames[3]);
    }

    [Fact]
    public void Stays_quiet_outside_story_mode_and_reports_on_return()
    {
        var frames = Report("0 foot", "1 outside", "1000 outside", "1001 vehicle");

        Assert.Empty(frames[1]);
        Assert.Empty(frames[2]);
        Assert.Equal([new PlayerInVehicle()], frames[3]);
    }

    private static State[][] Report(params string[] samples)
    {
        using var reporter = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "gta-frames"))
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;

        var frames = new State[samples.Length][];
        for (var i = 0; i < samples.Length; i++)
        {
            reporter.StandardInput.WriteLine(samples[i]);
            var packets = reporter.StandardOutput.ReadLine()!.Split('\t', StringSplitOptions.RemoveEmptyEntries);
            frames[i] = packets.Select(packet =>
            {
                var result = GameEventCodec.Decode(Encoding.UTF8.GetBytes(packet));
                Assert.True(result.IsSuccess, result.Error);
                return Assert.IsAssignableFrom<State>(result.GameEvent);
            }).ToArray();
        }
        reporter.StandardInput.Close();
        reporter.WaitForExit();
        Assert.Equal(0, reporter.ExitCode);
        return frames;
    }
}
