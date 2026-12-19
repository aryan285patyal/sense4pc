namespace Sense4Pc.Contracts;

/// <summary>
/// A normalized, game-agnostic fact about a game's current state or something that just happened in it.
/// </summary>
public abstract record GameEvent;

/// <summary>A Game Event reporting the current value of something that changes continuously. Each one replaces the last.</summary>
public abstract record State : GameEvent;

/// <summary>A Game Event reporting that something just happened. Delivered once.</summary>
public abstract record Moment : GameEvent;
