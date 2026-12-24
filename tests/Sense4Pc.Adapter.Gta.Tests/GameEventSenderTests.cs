using System.Net;
using System.Net.Sockets;
using System.Text;
using Sense4Pc.Contracts;

namespace Sense4Pc.Adapter.Gta.Tests;

public class GameEventSenderTests
{
    [Fact]
    public async Task Sends_the_wire_form_to_the_App_and_carries_on_when_it_is_gone()
    {
        using var app = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var sender = new GameEventSender(((IPEndPoint)app.Client.LocalEndPoint!).Port);

        sender.Send(new PlayerOnFoot());
        var packet = await app.ReceiveAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("""{"schemaVersion":1,"type":"playerOnFoot"}""", Encoding.UTF8.GetString(packet.Buffer));

        app.Dispose();
        for (var i = 0; i < 100; i++)
            sender.Send(new PlayerOnFoot());
    }
}
