using System.Net;
using System.Net.Sockets;
using Sense4Pc.Contracts;

namespace Sense4Pc.Adapter.Gta;

/// <summary>Sends Game Events to the App over localhost UDP, fire-and-forget: it never blocks or throws into the game (ADR 0004).</summary>
internal sealed class GameEventSender : IDisposable
{
    private readonly IPEndPoint _app;

    // Not connected, because on Windows a connected UDP socket reports an App that isn't running as an error.
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };

    public GameEventSender(int port = GameEventCodec.DefaultPort) => _app = new IPEndPoint(IPAddress.Loopback, port);

    public void Send(GameEvent gameEvent)
    {
        var packet = GameEventCodec.Encode(gameEvent);
        try
        {
            _socket.SendTo(packet, _app);
        }
        catch (SocketException)
        {
            // Lost, like any other UDP packet. The next repeat makes up for it.
        }
    }

    public void Dispose() => _socket.Dispose();
}
