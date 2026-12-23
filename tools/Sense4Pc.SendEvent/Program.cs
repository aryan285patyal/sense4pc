// Developer tool: sends one Game Event to the App over localhost UDP, for manual checks.
//   Sense4Pc.SendEvent <none|melee|pistol|rifle|shotgun> [--port N]
//   Sense4Pc.SendEvent fire <pistol|rifle|shotgun> [--port N]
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
else
{
    Console.Error.WriteLine($"usage: Sense4Pc.SendEvent <{string.Join('|', Enum.GetNames<WeaponClass>()).ToLowerInvariant()}> [--port N]");
    Console.Error.WriteLine("       Sense4Pc.SendEvent fire <weapon class> [--port N]");
    Console.Error.WriteLine("       Sense4Pc.SendEvent --raw '<json>' [--port N]");
    return 2;
}

using var client = new UdpClient();
await client.SendAsync(packet, new IPEndPoint(IPAddress.Loopback, port));
Console.WriteLine($"sent to 127.0.0.1:{port}: {Encoding.UTF8.GetString(packet)}");
return 0;
