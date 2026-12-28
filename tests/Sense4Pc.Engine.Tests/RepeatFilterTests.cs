using Sense4Pc.Contracts;

namespace Sense4Pc.Engine.Tests;

public class RepeatFilterTests
{
    private readonly SkippingClock _clock = new();
    private readonly RepeatFilter _filter;

    public RepeatFilterTests() => _filter = new RepeatFilter(_clock);

    [Fact]
    public void Lets_a_State_through_only_when_it_changes()
    {
        Assert.True(_filter.IsNews(new EquippedWeapon(WeaponClass.Pistol)));
        Assert.True(_filter.IsNews(new PlayerOnFoot()));
        Assert.False(_filter.IsNews(new EquippedWeapon(WeaponClass.Pistol)));
        Assert.False(_filter.IsNews(new PlayerOnFoot()));
        Assert.True(_filter.IsNews(new EquippedWeapon(WeaponClass.Rifle)));
        Assert.True(_filter.IsNews(new EquippedWeapon(WeaponClass.Pistol)));
    }

    [Fact]
    public void Getting_in_and_out_of_a_vehicle_is_news_each_time()
    {
        Assert.True(_filter.IsNews(new PlayerOnFoot()));
        Assert.True(_filter.IsNews(new PlayerInVehicle()));
        Assert.False(_filter.IsNews(new PlayerInVehicle()));
        Assert.True(_filter.IsNews(new PlayerOnFoot()));
    }

    [Fact]
    public void Every_Moment_is_news()
    {
        Assert.True(_filter.IsNews(new WeaponFired(WeaponClass.Pistol)));
        Assert.True(_filter.IsNews(new WeaponFired(WeaponClass.Pistol)));
    }

    [Fact]
    public void An_unchanged_State_is_news_again_after_the_adapter_was_quiet()
    {
        Assert.True(_filter.IsNews(new PlayerOnFoot()));
        for (var i = 0; i < 100; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(100));
            Assert.False(_filter.IsNews(new PlayerOnFoot()));
        }

        _clock.Advance(TimeSpan.FromSeconds(3));
        Assert.True(_filter.IsNews(new PlayerOnFoot()));
    }
}
