using System.Reflection;
using System.Text.Json;
using Sense4Pc.Contracts;

namespace Sense4Pc.Engine;

/// <summary>The fields of each Game Event type, under the names they have on the wire and in Profiles.</summary>
internal static class GameEventFields
{
    public static IEnumerable<PropertyInfo> Of(Type gameEvent) =>
        gameEvent.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(field => IsChoice(field) || IsNumber(field));

    public static PropertyInfo? Find(Type gameEvent, string name) => Of(gameEvent).FirstOrDefault(field => NameOf(field) == name);

    public static string NameOf(PropertyInfo field) => JsonNamingPolicy.CamelCase.ConvertName(field.Name);

    /// <summary>Fields a rule can match on.</summary>
    public static bool IsChoice(PropertyInfo field) => field.PropertyType.IsEnum;

    /// <summary>Fields an Effect setting can follow.</summary>
    public static bool IsNumber(PropertyInfo field) => field.PropertyType == typeof(double) || field.PropertyType == typeof(int);

    public static IEnumerable<string> ChoicesOf(PropertyInfo field) => Enum.GetNames(field.PropertyType).Select(JsonNamingPolicy.CamelCase.ConvertName);

    public static bool IsMoment(Type gameEvent) => gameEvent.IsSubclassOf(typeof(Moment));
}
