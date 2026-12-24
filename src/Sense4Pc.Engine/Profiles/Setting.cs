using System.Reflection;
using System.Text.Json;
using Sense4Pc.Contracts;

namespace Sense4Pc.Engine;

/// <summary>One number of an Effect: fixed, or following a field of the Game Event that drives it.</summary>
internal sealed class Setting
{
    private readonly double _fixed;
    private readonly PropertyInfo? _field;
    private readonly (double From, double To) _in, _out;

    private Setting(double value) => _fixed = value;

    private Setting(PropertyInfo field, (double, double) input, (double, double) output) =>
        (_field, _in, _out) = (field, input, output);

    /// <summary>Reads a setting that already passed the schema, for use with <paramref name="gameEvent"/>.</summary>
    /// <exception cref="ProfileException">The mapping can't work with that Game Event.</exception>
    public static Setting Read(JsonElement json, Type gameEvent)
    {
        if (json.ValueKind == JsonValueKind.Number)
            return new Setting(json.GetDouble());

        var name = json.GetProperty("from").GetString()!;
        if (GameEventFields.Find(gameEvent, name) is not { } field || !GameEventFields.IsNumber(field))
            throw new ProfileException($"follows '{name}', which this Game Event doesn't have as a number");
        var (input, output) = (Pair(json.GetProperty("in")), Pair(json.GetProperty("out")));
        if (input.From == input.To)
            throw new ProfileException("follows a range that starts and ends at the same value");
        return new Setting(field, input, output);
    }

    /// <summary>The value for <paramref name="gameEvent"/>. Values outside the "in" range stop at its ends.</summary>
    public double For(GameEvent gameEvent)
    {
        if (_field is null)
            return _fixed;
        var value = Convert.ToDouble(_field.GetValue(gameEvent));
        var progress = Math.Clamp((value - _in.From) / (_in.To - _in.From), 0, 1);
        return _out.From + progress * (_out.To - _out.From);
    }

    private static (double From, double To) Pair(JsonElement json) => (json[0].GetDouble(), json[1].GetDouble());
}
