using System.Text.Json;
using System.Text.Json.Nodes;
using Sense4Pc.Contracts;
using Sense4Pc.Device;

namespace Sense4Pc.Engine;

/// <summary>Turns Profile JSON into a <see cref="Profile"/>: first the JSON Schema, then the links the schema can't check.</summary>
internal sealed class ProfileReader(string folder)
{
    // People edit these by hand.
    private static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, AllowDuplicateProperties = false };

    internal static JsonNode? ParseJson(string json) => JsonNode.Parse(json, documentOptions: Lenient);

    private readonly List<string> _errors = [];
    private readonly Dictionary<string, HapticEffect> _sounds = [];

    public ProfileResult Read(string json)
    {
        try
        {
            return ReadChecked(json);
        }
        // System.Text.Json accepts these when parsing and only throws once the value is used, wherever that is.
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            return new ProfileResult(null, ["Profile: contains a number that is too large"]);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or ArgumentException)
        {
            return new ProfileResult(null, ["Profile: contains text that isn't valid, such as half of a \\ud800 escape"]);
        }
    }

    private ProfileResult ReadChecked(string json)
    {
        JsonNode? node;
        try
        {
            node = ParseJson(json);
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is { } line ? $" (line {line + 1})" : "";
            var reason = ex.Message.Split(" LineNumber:")[0].Split(" Path:")[0];
            return new ProfileResult(null, [$"Profile: not valid JSON{where}: {reason}"]);
        }
        if (node is not JsonObject)
            return new ProfileResult(null, ["Profile: must be a JSON object"]);

        _errors.AddRange(ProfileSchema.Check(node));
        if (_errors.Count > 0)
            return new ProfileResult(null, _errors);

        var root = JsonSerializer.SerializeToElement(node);
        var effects = root.GetProperty("effects").EnumerateObject().ToDictionary(effect => effect.Name, effect => effect.Value);
        foreach (var (name, effect) in effects)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl))
                _errors.Add("effects: an Effect's name can't be empty or contain line breaks");
            else
                Try($"effects.{name}", () => CheckEffect(name, effect));
        }

        var links = new List<ProfileLink>();
        foreach (var (index, link) in root.GetProperty("links").EnumerateArray().Index())
            links.Add(ReadLink($"links[{index}]", link, effects, DraftLink.Read(node["links"]![index]!)));

        return _errors.Count > 0
            ? new ProfileResult(null, _errors)
            : new ProfileResult(new Profile(root.GetProperty("game").GetString()!, links, node.AsObject(), json), []);
    }

    private void CheckEffect(string name, JsonElement effect)
    {
        // Links check this against their own Game Event; this also covers Effects no Link uses yet.
        foreach (var setting in effect.EnumerateObject().Where(setting => setting.Value.ValueKind == JsonValueKind.Object))
        {
            var from = setting.Value.GetProperty("from").GetString()!;
            if (!GameEventCodec.EventTypes.Values.Any(e => GameEventFields.Find(e, from) is { } field && GameEventFields.IsNumber(field)))
                throw new ProfileException($"{setting.Name} follows '{from}', which no Game Event has as a number");
        }

        switch (TypeOf(effect))
        {
            case "automatic" or "weapon" when Whole(effect, "end") <= Whole(effect, "start"):
                throw new ProfileException("end must be after start");
            case "automatic" when Whole(effect, "tickStart") > Whole(effect, "end"):
                throw new ProfileException("tickStart must be at or before end");
            case "sound":
                _sounds[name] = ReadSound(effect);
                break;
        }
    }

    private ProfileLink ReadLink(string path, JsonElement link, Dictionary<string, JsonElement> effects, DraftLink description)
    {
        var gameEvent = GameEventCodec.EventTypes[link.GetProperty("on").GetString()!];
        return new ProfileLink(
            description,
            gameEvent,
            ReadCondition(link, gameEvent),
            Output("leftTrigger", ReadTrigger),
            Output("rightTrigger", ReadTrigger),
            Output("haptic", ReadHaptic),
            Output("lightbar", ReadLightbar));

        T? Output<T>(string output, Func<string, JsonElement, Type, T> read) where T : class
        {
            if (!link.TryGetProperty(output, out var effectName))
                return null;
            var name = effectName.GetString()!;
            return Try($"{path}.{output}", () => effects.TryGetValue(name, out var effect)
                ? read(name, effect, gameEvent)
                : throw new ProfileException($"there is no Effect named '{name}'"));
        }
    }

    private static Func<GameEvent, LightbarColor> ReadLightbar(string name, JsonElement effect, Type gameEvent)
    {
        if (TypeOf(effect) != "lightbar")
            throw new ProfileException($"'{name}' is not a light bar Effect");
        var red = Setting.Read(effect.GetProperty("red"), gameEvent);
        var green = Setting.Read(effect.GetProperty("green"), gameEvent);
        var blue = Setting.Read(effect.GetProperty("blue"), gameEvent);
        return e => new LightbarColor((byte)Round(red.For(e)), (byte)Round(green.For(e)), (byte)Round(blue.For(e)));
    }

    private static Func<GameEvent, bool> ReadCondition(JsonElement link, Type gameEvent)
    {
        if (!link.TryGetProperty("when", out var when))
            return _ => true;
        var conditions = when.EnumerateObject()
            .Select(condition =>
            {
                var field = GameEventFields.Find(gameEvent, condition.Name)!;
                return (field, value: Enum.Parse(field.PropertyType, condition.Value.GetString()!, ignoreCase: true));
            })
            .ToList();
        return e => conditions.All(condition => condition.value.Equals(condition.field.GetValue(e)));
    }

    private static Func<GameEvent, TriggerEffect> ReadTrigger(string name, JsonElement effect, Type gameEvent)
    {
        switch (TypeOf(effect))
        {
            case "off":
                return _ => TriggerEffect.Off;
            case "automatic":
                var automatic = new TriggerEffect.Automatic(
                    Whole(effect, "start"), Whole(effect, "end"), Whole(effect, "tickStart"),
                    Whole(effect, "hardStrength"), Whole(effect, "tickStrength"), Whole(effect, "rpm"));
                return _ => automatic;
            case "resistance":
            {
                var (position, strength) = (Setting("position"), Setting("strength"));
                return e => OrOff(strength.For(e), s => new TriggerEffect.Resistance(Round(position.For(e)), s));
            }
            case "weapon":
            {
                var (start, end) = (Whole(effect, "start"), Whole(effect, "end"));
                var strength = Setting("strength");
                return e => OrOff(strength.For(e), s => new TriggerEffect.Weapon(start, end, s));
            }
            default:
                throw new ProfileException($"'{name}' is a haptic Effect, not a trigger Effect");
        }

        Setting Setting(string setting) => Engine.Setting.Read(effect.GetProperty(setting), gameEvent);

        static TriggerEffect OrOff(double strength, Func<int, TriggerEffect> effect) =>
            Round(strength) is > 0 and var whole ? effect(whole) : TriggerEffect.Off;
    }

    private Func<GameEvent, HapticEffect> ReadHaptic(string name, JsonElement effect, Type gameEvent)
    {
        var type = TypeOf(effect);
        if (type is "off" or "resistance" or "weapon" or "automatic" or "lightbar")
            throw new ProfileException($"'{name}' is a trigger Effect, not a haptic Effect");
        if (GameEventFields.IsMoment(gameEvent) && type == "continuous")
            throw new ProfileException($"'{name}' is continuous, but this Game Event is a Moment: use a pulse or a sound");
        if (!GameEventFields.IsMoment(gameEvent) && type != "continuous")
            throw new ProfileException($"'{name}' plays once, but this Game Event is a State: use a continuous Effect");

        var grips = effect.TryGetProperty("grips", out var choice) ? Enum.Parse<Grips>(choice.GetString()!, ignoreCase: true) : Grips.Both;
        switch (type)
        {
            case "pulse":
                var pulse = new HapticEffect.Pulse(Number("frequency"), Number("amplitude"), Ms("attackMs"), Ms("releaseMs"), Ms("durationMs")) { Grips = grips };
                return _ => pulse;
            case "sound":
                // Missing only if the Sound failed to load, which is already reported.
                var sound = _sounds.GetValueOrDefault(name);
                return _ => sound! with { Grips = grips };
            default:
                var frequency = Setting.Read(effect.GetProperty("frequency"), gameEvent);
                var amplitude = Setting.Read(effect.GetProperty("amplitude"), gameEvent);
                return e => new HapticEffect.Continuous(frequency.For(e), amplitude.For(e)) { Grips = grips };
        }

        double Number(string setting) => effect.GetProperty(setting).GetDouble();
        TimeSpan Ms(string setting) => TimeSpan.FromMilliseconds(Number(setting));
    }

    private HapticEffect.Sound ReadSound(JsonElement effect)
    {
        var file = effect.GetProperty("file").GetString()!;
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            var path = Path.GetFullPath(file, root);
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new ProfileException($"'{file}' must be inside the Profile's folder");
            return new HapticEffect.Sound(WavFile.Read(path), effect.TryGetProperty("volume", out var volume) ? volume.GetDouble() : 1);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            throw new ProfileException($"can't use '{file}': {(ex is FileNotFoundException or DirectoryNotFoundException ? "no such file" : ex.Message)}");
        }
    }

    private void Try(string path, Action read) => Try<object>(path, () => { read(); return null!; });

    private T? Try<T>(string path, Func<T> read) where T : class
    {
        try
        {
            return read();
        }
        catch (ProfileException ex)
        {
            _errors.Add($"{path}: {ex.Message}");
            return null;
        }
    }

    private static string TypeOf(JsonElement effect) => effect.GetProperty("type").GetString()!;

    // Not GetInt32: the schema allows 4.0 as a whole number, and GetInt32 doesn't.
    private static int Whole(JsonElement effect, string setting) => (int)effect.GetProperty(setting).GetDouble();

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
