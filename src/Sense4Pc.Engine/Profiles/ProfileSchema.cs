using System.Text.Json.Nodes;
using Json.Schema;
using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>
/// The JSON Schema for Profiles. It is generated from the Game Event types, so a new one can be used in
/// Profiles without touching this file. Editors use it too, for completion and checking.
/// </summary>
/// <remarks>
/// Alternatives are chosen with if/then on <c>type</c> and <c>on</c> rather than <c>oneOf</c>, so that a
/// mistake gives one error about the right alternative instead of one for each.
/// </remarks>
public static class ProfileSchema
{
    /// <summary>The schema, as indented JSON text.</summary>
    public static string Json { get; } = Create(forEditor: true).ToJsonString(new() { WriteIndented = true });

    private static readonly Lock Evaluating = new();
    // The reader compares start and end directly. Avoid evaluating hundreds of editor-only
    // conditions for each Effect while the store is waiting to reload a Profile.
    private static readonly Lazy<JsonSchema> Compiled = new(() => JsonSchema.FromText(Create(forEditor: false).ToJsonString()));

    internal static IReadOnlyList<string> Check(JsonNode profile)
    {
        EvaluationResults results;
        // JsonSchema.Net isn't thread-safe: two evaluations at once can let an invalid Profile through.
        lock (Evaluating)
            results = Compiled.Value.Evaluate(profile, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (results.IsValid)
            return [];
        return results.Details
            .Where(detail => !detail.IsValid && detail.Errors is not null && !detail.EvaluationPath.ToString().Contains("/if"))
            .SelectMany(detail => detail.Errors!.Select(error => Describe(detail, error.Key, error.Value)))
            .Distinct()
            .ToList();
    }

    private static string Describe(EvaluationResults detail, string keyword, string message)
    {
        var where = ProfilePath.FromPointer(detail.InstanceLocation.ToString());
        // An unknown property fails against the "false" schema of additionalProperties, which has no keyword.
        return keyword switch
        {
            "" => $"{where}: not a known setting here",
            "enum" => $"{where}: must be one of {string.Join(", ", AllowedAt(detail))}",
            // The message is: Required properties ["a","b"] are not present
            "required" => $"{where}: missing {string.Join(", ", message.Split('"').Where((_, i) => i % 2 == 1))}",
            _ => $"{where}: {message}",
        };
    }

    /// <summary>The values an <c>enum</c> that failed would have accepted.</summary>
    private static IEnumerable<string> AllowedAt(EvaluationResults detail)
    {
        JsonNode? schema = JsonNode.Parse(Json);
        foreach (var part in detail.EvaluationPath.ToString().TrimStart('#').Split('/', StringSplitOptions.RemoveEmptyEntries))
            schema = schema is JsonArray array ? array[int.Parse(part)] : schema?[part];
        return schema?["enum"]?.AsArray().Select(value => value!.ToString()) ?? [];
    }

    private static JsonObject Create(bool forEditor)
    {
        var events = GameEventCodec.EventTypes;
        return new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["title"] = "sense-4-pc Profile",
            ["type"] = "object",
            ["required"] = Array("profileVersion", "game", "effects", "links"),
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["$schema"] = new JsonObject { ["type"] = "string" },
                ["profileVersion"] = new JsonObject { ["const"] = Profile.Version },
                ["game"] = new JsonObject { ["type"] = "string", ["description"] = "The game ID. Must match the file name." },
                ["effects"] = new JsonObject
                {
                    ["type"] = "object",
                    ["description"] = "Effects by name, for the Links to use.",
                    ["additionalProperties"] = Effect(forEditor),
                },
                ["links"] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "What each Game Event does. The first Link that matches wins.",
                    ["items"] = OneOfKind("on", allRequired: false, kinds: events.ToDictionary(e => e.Key, e => Link(e.Value))),
                },
            },
        };
    }

    internal static JsonObject Effect(bool forEditor = false) => OneOfKind("type", allRequired: true, forEditor: forEditor, optional: ["volume", "grips"], kinds: new Dictionary<string, JsonObject>
    {
        ["off"] = new(),
        ["lightbar"] = new() { ["red"] = Setting(0, 255), ["green"] = Setting(0, 255), ["blue"] = Setting(0, 255) },
        ["resistance"] = new() { ["position"] = Setting(0, 9), ["strength"] = Setting(1, 8, mappedMin: 0) },
        ["weapon"] = new() { ["start"] = Whole(2, 7), ["end"] = Whole(3, 8), ["strength"] = Setting(1, 8, mappedMin: 0) },
        ["automatic"] = new()
        {
            ["start"] = Whole(1, TriggerEffect.Automatic.MaximumEnd - 1),
            ["end"] = Whole(2, TriggerEffect.Automatic.MaximumEnd),
            ["tickStart"] = Whole(1, TriggerEffect.Automatic.MaximumEnd),
            ["hardStrength"] = Whole(1, byte.MaxValue),
            ["tickStrength"] = Whole(1, byte.MaxValue),
            ["rpm"] = new JsonObject
            {
                ["type"] = "integer",
                ["minimum"] = (double)TriggerEffect.Automatic.MinimumRpm,
                ["maximum"] = (double)TriggerEffect.Automatic.MaximumRpm,
                ["multipleOf"] = (double)TriggerEffect.Automatic.RpmStep,
            },
        },
        ["pulse"] = new()
        {
            ["frequency"] = Number(10, 1000),
            ["amplitude"] = Number(0, 1),
            ["attackMs"] = Number(0, 5000),
            ["releaseMs"] = Number(0, 5000),
            ["durationMs"] = Number(1, 5000),
            ["grips"] = Grips(),
        },
        ["sound"] = new() { ["file"] = new JsonObject { ["type"] = "string" }, ["volume"] = Number(0, 1), ["grips"] = Grips() },
        ["continuous"] = new() { ["frequency"] = Setting(10, 1000), ["amplitude"] = Setting(0, 1), ["grips"] = Grips() },
    });

    private static JsonObject Grips() => new() { ["enum"] = Array("left", "right", "both"), ["description"] = "Where to play it. Both if left out." };

    private static JsonObject Link(Type gameEvent)
    {
        var choices = GameEventFields.Of(gameEvent).Where(GameEventFields.IsChoice).ToList();
        var when = new JsonObject();
        foreach (var field in choices)
            when[GameEventFields.NameOf(field)] = new JsonObject { ["enum"] = Array([.. GameEventFields.ChoicesOf(field)]) };

        var link = new JsonObject
        {
            ["when"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["properties"] = when },
            ["haptic"] = new JsonObject { ["type"] = "string" },
        };
        if (!GameEventFields.IsMoment(gameEvent))
        {
            link["leftTrigger"] = new JsonObject { ["type"] = "string" };
            link["rightTrigger"] = new JsonObject { ["type"] = "string" };
            link["lightbar"] = new JsonObject { ["type"] = "string" };
        }
        return link;
    }

    /// <summary>An object whose <paramref name="selector"/> property decides which other properties it has, and maybe needs.</summary>
    private static JsonObject OneOfKind(string selector, Dictionary<string, JsonObject> kinds, bool allRequired, string[]? optional = null, bool forEditor = false)
    {
        var alternatives = new JsonArray();
        foreach (var (kind, properties) in kinds)
        {
            var required = allRequired ? properties.Select(p => p.Key).Except(optional ?? []).ToArray() : [];
            properties[selector] = new JsonObject { ["const"] = kind };
            var constraints = new JsonObject
            {
                ["required"] = Array(required),
                ["additionalProperties"] = false,
                ["properties"] = properties,
            };
            if (forEditor && kind == "automatic")
                constraints["allOf"] = AutomaticPositions();
            alternatives.Add(new JsonObject
            {
                ["if"] = new JsonObject
                {
                    ["required"] = Array(selector),
                    ["properties"] = new JsonObject { [selector] = new JsonObject { ["const"] = kind } },
                },
                ["then"] = constraints,
            });
        }
        return new JsonObject
        {
            ["type"] = "object",
            ["required"] = Array(selector),
            ["properties"] = new JsonObject { [selector] = new JsonObject { ["enum"] = Array([.. kinds.Keys]) } },
            ["allOf"] = alternatives,
        };
    }

    // JSON Schema cannot compare siblings directly. One condition per possible end
    // constrains both start and tickStart, including in external editors.
    private static JsonArray AutomaticPositions()
    {
        var conditions = new JsonArray();
        for (var end = 2; end <= TriggerEffect.Automatic.MaximumEnd; end++)
        {
            conditions.Add(new JsonObject
            {
                ["if"] = new JsonObject { ["properties"] = new JsonObject { ["end"] = new JsonObject { ["const"] = end } } },
                ["then"] = new JsonObject
                {
                    ["properties"] = new JsonObject
                    {
                        ["start"] = new JsonObject { ["maximum"] = end - 1 },
                        ["tickStart"] = new JsonObject { ["maximum"] = end, ["description"] = "tickStart must be at or before end." },
                    },
                },
            });
        }
        return conditions;
    }

    /// <summary>A fixed number, or a mapping that follows a field of the Game Event.</summary>
    private static JsonObject Setting(double min, double max, double? mappedMin = null) => new()
    {
        ["if"] = new JsonObject { ["type"] = "object" },
        ["then"] = new JsonObject
        {
            ["description"] = "Follows a field of the Game Event: 'in' is that field's range, 'out' this setting's.",
            ["required"] = Array("from", "in", "out"),
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["from"] = new JsonObject { ["type"] = "string" },
                ["in"] = Pair(Number(-1e9, 1e9)),
                ["out"] = Pair(Number(mappedMin ?? min, max)),
            },
        },
        ["else"] = Number(min, max),
    };

    private static JsonObject Pair(JsonObject item) => new() { ["type"] = "array", ["minItems"] = 2, ["maxItems"] = 2, ["items"] = item };

    private static JsonObject Number(double min, double max) => new() { ["type"] = "number", ["minimum"] = min, ["maximum"] = max };

    private static JsonObject Whole(double min, double max) => new() { ["type"] = "integer", ["minimum"] = min, ["maximum"] = max };

    private static JsonArray Array(params string[] values) => new([.. values.Select(value => (JsonNode)value)]);
}
