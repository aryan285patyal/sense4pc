using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

public class LightbarTests
{
    private readonly FakeController _controller = new();

    [Fact]
    public void Each_wanted_level_changes_the_lightbar_once_without_touching_the_triggers()
    {
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, new ManualTime());
        for (var stars = 0; stars <= 5; stars++)
        {
            engine.Handle(new WantedLevel(stars));
            engine.Handle(new WantedLevel(stars));
        }

        Assert.Empty(_controller.TriggerWrites);
        Assert.Equal(6, _controller.LightbarWrites.Distinct().Count());
        Assert.Equal(default, _controller.LightbarWrites[0]);
        Assert.Equal(new LightbarColor(255, 0, 0), _controller.LightbarWrites[^1]);
    }

    [Fact]
    public void A_profile_can_map_the_star_count_to_another_color()
    {
        var profile = Profiles.Create(
            """ "alert":{"type":"lightbar","red":10,"green":0,"blue":{"from":"stars","in":[0,5],"out":[0,250]}} """,
            """ {"on":"wantedLevel","lightbar":"alert"} """);
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), profile, new ManualTime());
        engine.Handle(new WantedLevel(2));
        _controller.Plug(false);
        _controller.Plug(true);
        engine.Use(Profiles.Gta);

        Assert.Equal([new LightbarColor(10, 0, 100), new LightbarColor(10, 0, 100), new LightbarColor(102, 0, 0)],
            _controller.LightbarWrites);
    }

    [Fact]
    public void A_silent_adapter_clears_the_lightbar_and_reconnect_cannot_restore_stale_stars()
    {
        var clock = new ManualTime();
        var engine = new EffectEngine(_controller, new FakeHapticOutput(), Profiles.Gta, clock);
        engine.Handle(new WantedLevel(5));
        clock.Advance(TimeSpan.FromMilliseconds(500));
        _controller.Plug(false);
        _controller.Plug(true);
        Assert.Equal([new LightbarColor(255, 0, 0), default, default], _controller.LightbarWrites);
    }
}
