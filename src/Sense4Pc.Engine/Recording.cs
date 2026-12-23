using System.Text;
using System.Text.Json;
using Sense4Pc.Contracts;

namespace Sense4Pc.Engine;

/// <summary>One Game Event in a <see cref="Recording"/>; <paramref name="At"/> is its offset from the first one.</summary>
public sealed record RecordedGameEvent(TimeSpan At, GameEvent GameEvent);

/// <summary>
/// A captured stream of Game Events that can be replayed without the game running. Written by
/// <see cref="RecordingWriter"/>.
/// </summary>
/// <remarks>
/// On disk it is JSON Lines: a header <c>{"schemaVersion":1}</c>, then one
/// <c>{"atMs":12.5,"event":{…}}</c> per Game Event, where <c>event</c> is its wire form (ADR 0004).
/// </remarks>
public sealed class Recording
{
    private Recording(IReadOnlyList<RecordedGameEvent> events) => Events = events;

    public IReadOnlyList<RecordedGameEvent> Events { get; }

    /// <summary>Reads a whole Recording, so a bad one is refused before any of it replays.</summary>
    /// <exception cref="InvalidDataException">
    /// The file isn't a Recording, is damaged, or uses another Game Event schema version. The message is fit to show the user.
    /// </exception>
    public static Recording Load(string path)
    {
        var lines = File.ReadAllText(path).Split('\n');
        CheckHeader(lines[0]);

        var events = new List<RecordedGameEvent>();
        var previous = TimeSpan.Zero;
        for (var i = 1; i < lines.Length; i++)
        {
            // Every finished line ends in a newline, so whatever follows the last one is empty or was
            // cut off mid-write (a crash, a full disk). Everything before it is still good.
            if (i == lines.Length - 1 && !IsJsonObject(lines[i]))
                break;
            var lineNumber = i + 1;
            var recorded = ParseLine(lines[i], lineNumber);
            if (recorded.At < previous)
                throw Damaged(lineNumber, "atMs is earlier than the line before");
            events.Add(recorded);
            previous = recorded.At;
        }
        return new Recording(events);
    }

    private static void CheckHeader(string line)
    {
        using var header = TryParseObject(line);
        if (header is null
            || !header.RootElement.TryGetProperty("schemaVersion", out var version)
            || version.ValueKind != JsonValueKind.Number)
            throw new InvalidDataException("This file is not a Recording.");
        if (!version.TryGetInt32(out var number) || number != GameEventCodec.SchemaVersion)
            throw new InvalidDataException(
                $"This Recording uses Game Event schema version {version.GetRawText()}, but this version of sense-4-pc only understands version {GameEventCodec.SchemaVersion}.");
    }

    private static RecordedGameEvent ParseLine(string line, int lineNumber)
    {
        using var document = TryParseObject(line) ?? throw Damaged(lineNumber, "not a JSON object");

        if (!document.RootElement.TryGetProperty("atMs", out var atMs)
            || atMs.ValueKind != JsonValueKind.Number
            || !atMs.TryGetDouble(out var milliseconds)
            || !(milliseconds >= 0 && milliseconds < TimeSpan.MaxValue.TotalMilliseconds))
            throw Damaged(lineNumber, "atMs is missing or out of range");

        if (!document.RootElement.TryGetProperty("event", out var wire))
            throw Damaged(lineNumber, "event is missing");
        var decoded = GameEventCodec.Decode(Encoding.UTF8.GetBytes(wire.GetRawText()));
        if (!decoded.IsSuccess)
            throw Damaged(lineNumber, decoded.Error!);

        return new RecordedGameEvent(TimeSpan.FromMilliseconds(milliseconds), decoded.GameEvent!);
    }

    private static bool IsJsonObject(string line)
    {
        using var document = TryParseObject(line);
        return document is not null;
    }

    private static JsonDocument? TryParseObject(string line)
    {
        try
        {
            var document = JsonDocument.Parse(line);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
                return document;
            document.Dispose();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static InvalidDataException Damaged(int lineNumber, string reason) =>
        new($"Line {lineNumber} of this Recording is damaged: {reason}");

    /// <summary>Hands every Game Event to <paramref name="handle"/> with its recorded timing. Completes after the last one.</summary>
    public async Task ReplayAsync(Action<GameEvent> handle, TimeProvider clock, CancellationToken cancellationToken)
    {
        var start = clock.GetTimestamp();
        foreach (var (at, gameEvent) in Events)
        {
            // Measured from the start, so late wake-ups don't add up.
            var wait = at - clock.GetElapsedTime(start);
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, clock, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            handle(gameEvent);
        }
    }
}
