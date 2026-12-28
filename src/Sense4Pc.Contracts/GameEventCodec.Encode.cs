using System.Globalization;
using System.Text;

namespace Sense4Pc.Contracts;

public static partial class GameEventCodec
{
    public static byte[] Encode(GameEvent gameEvent)
    {
        var type = gameEvent.GetType();
        if (!NamesByType.TryGetValue(type, out var typeName))
            throw new ArgumentException($"{type.Name} is not a registered Game Event type.", nameof(gameEvent));

        // Written by hand so both builds share one encoder without dependencies. Names and enum values are plain
        // identifiers, so nothing needs escaping.
        var json = new StringBuilder($"{{\"schemaVersion\":{SchemaVersion},\"type\":\"{typeName}\"");
        foreach (var property in type.GetProperties())
            json.Append($",\"{CamelCase(property.Name)}\":{ToJson(property.GetValue(gameEvent))}");
        return Encoding.UTF8.GetBytes(json.Append('}').ToString());
    }

    private static string ToJson(object? value) => value switch
    {
        Enum name => $"\"{CamelCase(name.ToString())}\"",
        int number => number.ToString(CultureInfo.InvariantCulture),
        double number when double.IsNaN(number) || double.IsInfinity(number) => throw new ArgumentException($"JSON has no way to write {number}."),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        _ => throw new NotSupportedException($"Encoding a {value?.GetType().Name ?? "null"} field isn't supported yet; add it here."),
    };

    private static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);
}
