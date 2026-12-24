// Developer tool: sends one Game Event to the App over localhost UDP, for manual checks.
//   Sense4Pc.SendEvent <none|melee|pistol|rifle|shotgun> [--port N]
//   Sense4Pc.SendEvent fire <pistol|rifle|shotgun> [--port N]
//   Sense4Pc.SendEvent rpm <from> <to> <seconds> [--port N]   (engine speed 0 to 1, sent 60 times a second)
//   Sense4Pc.SendEvent --raw '<json>' [--port N]
using System.Net;
using System.Net.Sockets;
using System.Text;
using Sense4Pc.Contracts;

var port = GameEventCodec.DefaultPort;
var rest = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--port" && i + 1 < args.Length && int.TryParse(args[i + 1], out var p)) { port = p; i++; }
    else rest.Add(args[i]);
}

byte[] packet;
if (rest is ["--raw", var raw])
{
    packet = Encoding.UTF8.GetBytes(raw);
}
else if (rest is [var name] && Enum.TryParse<WeaponClass>(name, ignoreCase: true, out var weaponClass))
{
    packet = GameEventCodec.Encode(new EquippedWeapon(weaponClass));
}
else if (rest is ["fire", var fired] && Enum.TryParse(fired, ignoreCase: true, out weaponClass))
{
    packet = GameEventCodec.Encode(new WeaponFired(weaponClass));
}
else if (rest is ["rpm", var fromText, var toText, var secondsText]
    && Number(fromText) is { } from && Number(toText) is { } to && Number(secondsText) is { } seconds)
{
    using var sweep = new UdpClient();
    var steps = Math.Max(1, (int)(seconds * 60));
    for (var step = 0; step <= steps; step++)
    {
        var telemetry = new VehicleTelemetry(from + (to - from) * step / steps);
        await sweep.SendAsync(GameEventCodec.Encode(telemetry), new IPEndPoint(IPAddress.Loopback, port));
        await Task.Delay(TimeSpan.FromSeconds(1.0 / 60));
    }
    Console.WriteLine($"sent {steps + 1} vehicleTelemetry Game Events to 127.0.0.1:{port}");
    return 0;
}
else
{
    Console.Error.WriteLine($"usage: Sense4Pc.SendEvent <{string.Join('|', Enum.GetNames<WeaponClass>()).ToLowerInvariant()}> [--port N]");
    Console.Error.WriteLine("       Sense4Pc.SendEvent fire <weapon class> [--port N]");
    Console.Error.WriteLine("       Sense4Pc.SendEvent rpm <from 0-1> <to 0-1> <seconds> [--port N]");
    Console.Error.WriteLine("       Sense4Pc.SendEvent --raw '<json>' [--port N]");
    return 2;
}

using var client = new UdpClient();
await client.SendAsync(packet, new IPEndPoint(IPAddress.Loopback, port));
Console.WriteLine($"sent to 127.0.0.1:{port}: {Encoding.UTF8.GetString(packet)}");
return 0;

static double? Number(string text) =>
    double.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : null;
