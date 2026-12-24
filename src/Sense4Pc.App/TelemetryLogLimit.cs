using Sense4Pc.Contracts;

namespace Sense4Pc.App;

/// <summary>
/// Lets one <see cref="VehicleTelemetry"/> a second into the log, and everything else. It changes with every packet,
/// and drawing 60 lines a second makes so much garbage that the collector's pauses break up the haptics.
/// </summary>
internal sealed class TelemetryLogLimit
{
    private long _next;

    public bool Allows(GameEvent gameEvent)
    {
        if (gameEvent is not VehicleTelemetry)
            return true;
        if (Environment.TickCount64 < _next)
            return false;
        _next = Environment.TickCount64 + 1000;
        return true;
    }
}
