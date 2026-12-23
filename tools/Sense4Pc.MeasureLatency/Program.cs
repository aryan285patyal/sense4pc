// Developer tool: measures Game Event -> actuator latency on real hardware.
//
// Sends WeaponFired Moments to the running App and watches the DualSense's own accelerometer for the
// buzz. The number covers everything: UDP, Engine, audio stack, USB, the actuator starting to move,
// and the sensor report coming back (USB reports arrive every 4 ms or so), so it slightly overstates
// what a player feels. Lay the controller still on something soft and don't touch it.
//
//   Sense4Pc.MeasureLatency [shots]
using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Sense4Pc.Contracts;
using Sense4Pc.Device.Linux;

const double TargetMs = 30;
const int AccelerometerOffset = 22; // three little-endian Int16s in USB input report 0x01
const int BaselineReports = 60;
const double TimeoutMs = 300;

var shots = args is [var count] && int.TryParse(count, out var n) && n > 0 ? n : 50;
if (HidrawController.FindDualSense() is not { } device)
{
    Console.Error.WriteLine("No USB DualSense found.");
    return 1;
}

using var controller = new FileStream(device, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 0);
using var client = new UdpClient();
var app = new IPEndPoint(IPAddress.Loopback, GameEventCodec.DefaultPort);
var packet = GameEventCodec.Encode(new WeaponFired(WeaponClass.Pistol));
var report = new byte[64];
var latencies = new List<double>();
int missed = 0, falseStarts = 0;

for (var shot = 0; shot < shots; shot++)
{
    // Let the last buzz die down, varying the gap so shots don't line up with the audio clock.
    ReadFor(400 + Random.Shared.Next(50));

    var baseline = new double[BaselineReports][];
    for (var i = 0; i < BaselineReports; i++)
        baseline[i] = ReadAccelerometer();
    var mean = Enumerable.Range(0, 3).Select(axis => baseline.Average(sample => sample[axis])).ToArray();
    var quiet = baseline.Max(Movement);
    var threshold = Math.Max(quiet * 2, 60);

    // Control: with nothing sent, the same threshold must not trip.
    var control = Stopwatch.GetTimestamp();
    var disturbed = false;
    while (Stopwatch.GetElapsedTime(control).TotalMilliseconds < 60)
        disturbed |= Movement(ReadAccelerometer()) > threshold;
    if (disturbed)
    {
        falseStarts++;
        continue;
    }

    var sent = Stopwatch.GetTimestamp();
    client.Send(packet, app);
    double elapsed;
    do
    {
        var moved = Movement(ReadAccelerometer()) > threshold;
        elapsed = Stopwatch.GetElapsedTime(sent).TotalMilliseconds;
        if (moved)
            break;
    }
    while (elapsed < TimeoutMs);

    if (elapsed < TimeoutMs)
        latencies.Add(elapsed);
    else
        missed++;

    double Movement(double[] sample) =>
        Math.Sqrt(sample.Select((value, axis) => (value - mean[axis]) * (value - mean[axis])).Sum());
}

Console.WriteLine($"shots {shots}, felt {latencies.Count}, missed {missed}, skipped because the controller moved {falseStarts}");
if (latencies.Count == 0)
{
    Console.WriteLine("Nothing felt. Is the App running with haptics on?");
    return 1;
}
latencies.Sort();
var p95 = Percentile(0.95);
Console.WriteLine($"latency ms: min {latencies[0]:F1}, median {Percentile(0.5):F1}, p95 {p95:F1}, max {latencies[^1]:F1}");
Console.WriteLine($"target {TargetMs} ms: {(p95 <= TargetMs ? "met" : "MISSED")} at p95");
return 0;

double Percentile(double fraction) => latencies[(int)Math.Ceiling(fraction * latencies.Count) - 1];

double[] ReadAccelerometer()
{
    do
        controller.ReadExactly(report.AsSpan(0, 64));
    while (report[0] != 0x01);
    return [Axis(0), Axis(1), Axis(2)];

    double Axis(int index) => BinaryPrimitives.ReadInt16LittleEndian(report.AsSpan(AccelerometerOffset + 2 * index));
}

void ReadFor(int milliseconds)
{
    var start = Stopwatch.GetTimestamp();
    while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < milliseconds)
        ReadAccelerometer();
}
