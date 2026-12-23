using System.Net;
using System.Net.Sockets;
using Sense4Pc.Contracts;

namespace Sense4Pc.Engine;

/// <summary>
/// Listens on localhost UDP for Game Events from Game Adapters (ADR 0004). Packets that fail to
/// decode are reported through <see cref="Rejected"/> and dropped; nothing a sender does can stop it.
/// </summary>
public sealed class GameEventReceiver : IAsyncDisposable
{
    private readonly UdpClient _socket;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;

    private GameEventReceiver(UdpClient socket)
    {
        _socket = socket;
        Port = ((IPEndPoint)socket.Client.LocalEndPoint!).Port;
        _loop = Task.Run(ReceiveLoop);
    }

    /// <summary>The bound port; useful when started on port 0.</summary>
    public int Port { get; }

    /// <summary>A packet decoded to a Game Event. Raised on the receive thread.</summary>
    public event Action<GameEvent>? Received;

    /// <summary>A packet was dropped; the argument says why. Raised on the receive thread.</summary>
    public event Action<string>? Rejected;

    /// <summary>A <see cref="Received"/> handler threw. The receiver keeps going.</summary>
    public event Action<Exception>? HandlerFailed;

    /// <summary>Binds to 127.0.0.1 on <paramref name="port"/> and starts receiving.</summary>
    public static GameEventReceiver Start(int port = GameEventCodec.DefaultPort) =>
        new(new UdpClient(new IPEndPoint(IPAddress.Loopback, port)));

    private async Task ReceiveLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            UdpReceiveResult packet;
            try
            {
                packet = await _socket.ReceiveAsync(_stop.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (SocketException)
            {
                // e.g. ICMP port-unreachable surfaced on some platforms; back off briefly and keep listening.
                try { await Task.Delay(TimeSpan.FromMilliseconds(100), _stop.Token); }
                catch (OperationCanceledException) { return; }
                continue;
            }

            DecodeResult result;
            try
            {
                result = GameEventCodec.Decode(packet.Buffer);
            }
            catch (Exception ex)
            {
                // The codec should never throw; if it does, drop the packet rather than the receiver.
                result = DecodeResult.Failure($"Decoder error: {ex.Message}");
            }
            if (!result.IsSuccess)
            {
                Rejected?.Invoke(result.Error!);
                continue;
            }

            try
            {
                Received?.Invoke(result.GameEvent!);
            }
            catch (Exception ex)
            {
                HandlerFailed?.Invoke(ex);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _loop;
        _socket.Dispose();
        _stop.Dispose();
    }
}
