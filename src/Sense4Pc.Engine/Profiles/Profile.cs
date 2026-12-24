using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>A Profile, or every reason the text wasn't one. The errors are fit to show the user.</summary>
public sealed record ProfileResult(Profile? Profile, IReadOnlyList<string> Errors);

/// <summary>
/// Maps one game's Game Events to Effects (see CONTEXT.md). Always valid: made only by <see cref="Parse"/>
/// and <see cref="BuiltIn"/>.
/// </summary>
public sealed class Profile
{
    /// <summary>The only Profile format version this build understands.</summary>
    public const int Version = 1;

    internal Profile(string game, IReadOnlyList<ProfileRule> rules) => (Game, Rules) = (game, rules);

    /// <summary>The ID of the game this is for, e.g. <c>gta-v-enhanced</c>.</summary>
    public string Game { get; }

    private IReadOnlyList<ProfileRule> Rules { get; }

    /// <summary>
    /// What <paramref name="state"/> does to <paramref name="trigger"/>, or null if this Profile never drives
    /// that trigger from this type of State. No resistance if it does, but no rule matches this one.
    /// </summary>
    internal TriggerEffect? TriggerEffectFor(State state, Trigger trigger) =>
        RulesFor(state).Any(rule => rule.For(trigger) is not null)
            ? Match(state)?.For(trigger)?.Invoke(state) ?? TriggerEffect.Off
            : null;

    /// <summary>The haptic Effect <paramref name="gameEvent"/> plays, if any.</summary>
    internal HapticEffect? HapticFor(GameEvent gameEvent) => Match(gameEvent)?.Haptic?.Invoke(gameEvent);

    /// <summary>Whether any rule plays a haptic Effect for this type of Game Event.</summary>
    internal bool HasHapticFor(GameEvent gameEvent) => RulesFor(gameEvent).Any(rule => rule.Haptic is not null);

    private ProfileRule? Match(GameEvent gameEvent) => RulesFor(gameEvent).FirstOrDefault(rule => rule.Matches(gameEvent));

    private IEnumerable<ProfileRule> RulesFor(GameEvent gameEvent) => Rules.Where(rule => rule.GameEvent == gameEvent.GetType());

    /// <summary>Reads a Profile from JSON. WAV clips are looked up in <paramref name="folder"/>.</summary>
    public static ProfileResult Parse(string json, string folder) => new ProfileReader(folder).Read(json);

    /// <summary>The JSON text of the Built-in Profile for <paramref name="game"/>.</summary>
    /// <exception cref="ArgumentException">There is none.</exception>
    public static string BuiltInJson(string game)
    {
        using var stream = typeof(Profile).Assembly.GetManifestResourceStream($"{game}.json")
            ?? throw new ArgumentException($"There is no Built-in Profile for '{game}'.", nameof(game));
        return new StreamReader(stream).ReadToEnd();
    }

    /// <summary>The Built-in Profile for <paramref name="game"/>.</summary>
    public static Profile BuiltIn(string game)
    {
        var result = Parse(BuiltInJson(game), folder: "");
        return result.Profile ?? throw new InvalidOperationException($"The Built-in Profile for '{game}' is broken: {string.Join("; ", result.Errors)}");
    }
}

/// <summary>What one Game Event type does when it matches.</summary>
internal sealed record ProfileRule(
    Type GameEvent,
    Func<GameEvent, bool> Matches,
    Func<GameEvent, TriggerEffect>? LeftTrigger,
    Func<GameEvent, TriggerEffect>? RightTrigger,
    Func<GameEvent, HapticEffect>? Haptic)
{
    public Func<GameEvent, TriggerEffect>? For(Trigger trigger) => trigger == Trigger.Left ? LeftTrigger : RightTrigger;
}
