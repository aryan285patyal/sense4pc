using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Sense4Pc.Contracts;

namespace Sense4Pc.Engine.Tests;

public class GameEventReceiverTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Bad_packets_are_reported_and_ignored_and_good_ones_still_arrive()
    {
        var received = new BlockingCollection<GameEvent>();
        var rejected = new BlockingCollection<string>();
        await using var receiver = GameEventReceiver.Start(port: 0);
        receiver.Received += received.Add;
        receiver.Rejected += rejected.Add;

        using var sender = new UdpClient();
        var target = new IPEndPoint(IPAddress.Loopback, receiver.Port);
        await sender.SendAsync(Encoding.UTF8.GetBytes("not json at all"), target, TestContext.Current.CancellationToken);
        await sender.SendAsync(Encoding.UTF8.GetBytes("""{"schemaVersion":99,"type":"equippedWeapon","weaponClass":"pistol"}"""), target, TestContext.Current.CancellationToken);
        await sender.SendAsync(GameEventCodec.Encode(new EquippedWeapon(WeaponClass.Pistol)), target, TestContext.Current.CancellationToken);

        Assert.True(rejected.TryTake(out var firstReason, Timeout));
        Assert.Contains("JSON", firstReason);
        Assert.True(rejected.TryTake(out var secondReason, Timeout));
        Assert.Contains("schemaVersion", secondReason);
        Assert.True(received.TryTake(out var gameEvent, Timeout));
        Assert.Equal(new EquippedWeapon(WeaponClass.Pistol), gameEvent);
    }

    [Fact]
    public async Task A_handler_that_throws_does_not_stop_the_receiver()
    {
        var received = new BlockingCollection<GameEvent>();
        await using var receiver = GameEventReceiver.Start(port: 0);
        var first = true;
        receiver.Received += gameEvent =>
        {
            if (first) { first = false; throw new InvalidOperationException("boom"); }
            received.Add(gameEvent);
        };

        using var sender = new UdpClient();
        var target = new IPEndPoint(IPAddress.Loopback, receiver.Port);
        await sender.SendAsync(GameEventCodec.Encode(new EquippedWeapon(WeaponClass.Pistol)), target, TestContext.Current.CancellationToken);
        await sender.SendAsync(GameEventCodec.Encode(new EquippedWeapon(WeaponClass.Rifle)), target, TestContext.Current.CancellationToken);

        Assert.True(received.TryTake(out var gameEvent, Timeout));
        Assert.Equal(new EquippedWeapon(WeaponClass.Rifle), gameEvent);
    }
}
