using Sense4Pc.Contracts;

namespace Sense4Pc.Engine;

/// <summary>
/// Tells news from repeats in a stream of Game Events, for showing them to a person. Game Adapters send every State
/// many times a second even when nothing changes. Not thread-safe.
/// </summary>
public sealed class RepeatFilter(TimeProvider clock)
{
    /// <summary>After this long without a State, the same one again means the adapter is back, not a repeat.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(2);

    private readonly Dictionary<Type, (State State, long At)> _latest = [];

    /// <summary>True for every Moment, and for a State that differs from the one it replaces or follows a quiet spell.</summary>
    public bool IsNews(GameEvent gameEvent)
    {
        if (gameEvent is not State state)
            return true;

        // These two replace each other, so they share a slot.
        var slot = state is PlayerInVehicle ? typeof(PlayerOnFoot) : state.GetType();
        var now = clock.GetTimestamp();
        var isRepeat = _latest.TryGetValue(slot, out var previous)
            && previous.State == state
            && clock.GetElapsedTime(previous.At, now) < Quiet;
        _latest[slot] = (state, now);
        return !isRepeat;
    }
}
