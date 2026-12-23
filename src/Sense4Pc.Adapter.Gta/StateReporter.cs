using Sense4Pc.Contracts;

namespace Sense4Pc.Adapter.Gta;

/// <summary>
/// Decides which States to send on each frame: a changed one right away, and all of them ten times a second, so an App
/// that starts late or misses a packet catches up. Outside story mode it does nothing (ADR 0003).
/// </summary>
internal sealed class StateReporter(IGtaGame game, Action<State> send)
{
    private static readonly TimeSpan RepeatEvery = TimeSpan.FromMilliseconds(100);

    private State? _player;
    private State? _weapon;
    private TimeSpan? _nextRepeat;

    /// <summary>Call once per frame. <paramref name="now"/> is the time on any clock that never goes back.</summary>
    public void Tick(TimeSpan now)
    {
        if (!game.InStoryMode)
            return;

        var due = _nextRepeat ?? now;
        var repeat = now >= due;
        if (repeat)
        {
            // Counted from when it was due, not from this frame, so the rate doesn't drop with the frame rate. After
            // a long pause it starts over instead of catching up.
            _nextRepeat = (now - due < RepeatEvery ? due : now) + RepeatEvery;
        }

        SendIfDue(ref _player, game.InVehicle ? new PlayerInVehicle() : new PlayerOnFoot(), repeat);
        SendIfDue(ref _weapon, new EquippedWeapon(GtaWeaponGroups.ClassOf(game.WeaponGroup)), repeat);
    }

    private void SendIfDue(ref State? previous, State current, bool repeat)
    {
        if (!repeat && current == previous)
            return;
        previous = current;
        send(current);
    }
}
