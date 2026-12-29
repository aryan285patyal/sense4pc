using System.Text.Json.Nodes;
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

    internal Profile(string game, IReadOnlyList<ProfileLink> links, JsonObject source, string json) =>
        (Game, Links, Source, Json) = (game, links, source, json);

    internal string Json { get; }

    internal JsonObject Source { get; }

    /// <summary>The ID of the game this is for, e.g. <c>gta-v-enhanced</c>.</summary>
    public string Game { get; }

    private IReadOnlyList<ProfileLink> Links { get; }

    /// <summary>Resolve one event against its first matching Link and the outputs driven by its type.</summary>
    internal ProfileOutputs Resolve(GameEvent gameEvent)
    {
        var links = Links.Where(link => link.GameEvent == gameEvent.GetType());
        var match = links.FirstOrDefault(link => link.Matches(gameEvent));
        return new ProfileOutputs(match, TriggerFor(Trigger.Left), TriggerFor(Trigger.Right),
            match?.Haptic?.Invoke(gameEvent), links.Any(link => link.Haptic is not null),
            links.Any(link => link.Lightbar is not null) ? match?.Lightbar?.Invoke(gameEvent) ?? default(LightbarColor) : null);

        // A State releases a trigger driven by its type when its matching Link omits that trigger.
        TriggerEffect? TriggerFor(Trigger trigger) =>
            links.Any(link => link.For(trigger) is not null)
                ? match?.For(trigger)?.Invoke(gameEvent) ?? TriggerEffect.Off
                : null;
    }

    /// <summary>Reads a Profile from JSON. Sounds are looked up in <paramref name="folder"/>.</summary>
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

internal readonly record struct ProfileOutputs(
    ProfileLink? Link, TriggerEffect? Left, TriggerEffect? Right, HapticEffect? Haptic, bool DrivesHaptics, LightbarColor? Lightbar)
{
    public TriggerEffect? For(Trigger trigger) => trigger == Trigger.Left ? Left : Right;
}

/// <summary>What one Game Event type does when it matches.</summary>
internal sealed record ProfileLink(
    DraftLink Description,
    Type GameEvent,
    Func<GameEvent, bool> Matches,
    Func<GameEvent, TriggerEffect>? LeftTrigger,
    Func<GameEvent, TriggerEffect>? RightTrigger,
    Func<GameEvent, HapticEffect>? Haptic,
    Func<GameEvent, LightbarColor>? Lightbar)
{
    public Func<GameEvent, TriggerEffect>? For(Trigger trigger) => trigger == Trigger.Left ? LeftTrigger : RightTrigger;
}
