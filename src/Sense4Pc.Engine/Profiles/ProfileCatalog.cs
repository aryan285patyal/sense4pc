using System.Text.Json.Nodes;
using Sense4Pc.Contracts;

namespace Sense4Pc.Engine;

public sealed record ProfileGame(string Id, string DisplayName, bool IsBuiltIn, DateTime? LastChangedUtc);
public sealed record LinkEvent(string On, string? Weapon, string DisplayName, string Group, bool IsMoment);
public sealed record SettingRange(double? Minimum, double? Maximum, bool Whole, IReadOnlyList<string> Choices, bool Optional, double? Step = null);

public sealed partial class ProfileStore
{
    private static readonly Dictionary<string, string> Games = new() { ["gta-v-enhanced"] = "GTA V Enhanced" };
    public static IReadOnlyList<string> SupportedGames { get; } = Games.Keys.ToArray();

    public ProfileGame Game
    {
        get
        {
            var file = new FileInfo(UserProfilePath);
            return new ProfileGame(_game, Games[_game], !file.Exists, file.Exists ? file.LastWriteTimeUtc : null);
        }
    }
}

public static class ProfileCatalog
{
    public static IReadOnlyList<LinkEvent> Events { get; } = GameEventCodec.EventTypes.SelectMany(Describe).ToArray();

    private static IEnumerable<LinkEvent> Describe(KeyValuePair<string, Type> entry)
    {
        var (on, type) = entry;
        var moment = GameEventFields.IsMoment(type);
        if (GameEventFields.Find(type, "weaponClass") is { } field)
        {
            var action = moment ? "fired" : "equipped";
            yield return new LinkEvent(on, null, $"Any weapon {action}", "Weapons", moment);
            foreach (var weapon in GameEventFields.ChoicesOf(field))
                yield return new LinkEvent(on, weapon, $"{char.ToUpperInvariant(weapon[0])}{weapon[1..]} {action}", "Weapons", moment);
            yield break;
        }

        var (name, group) = on switch
        {
            "playerOnFoot" => ("On foot", "Other"),
            "playerInVehicle" => ("In vehicle", "Vehicles"),
            "vehicleTelemetry" => ("Engine speed", "Vehicles"),
            "wantedLevel" => ("Wanted level", "Other"),
            _ => (type.Name, "Other"),
        };
        yield return new LinkEvent(on, null, name, group, moment);
    }

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, SettingRange>> Settings { get; } =
        ProfileSchema.Effect()["allOf"]!.AsArray().ToDictionary(
            alternative => alternative!["then"]!["properties"]!["type"]!["const"]!.GetValue<string>(),
            alternative => Ranges(alternative!["then"]!));

    private static IReadOnlyDictionary<string, SettingRange> Ranges(JsonNode schema)
    {
        var required = schema["required"]!.AsArray().Select(name => name!.GetValue<string>()).ToHashSet();
        return schema["properties"]!.AsObject().Where(pair => pair.Key != "type").ToDictionary(pair => pair.Key, pair =>
        {
            var setting = pair.Value!["else"] ?? pair.Value!;
            return new SettingRange(
                setting["minimum"]?.GetValue<double>(), setting["maximum"]?.GetValue<double>(),
                setting["type"]?.GetValue<string>() == "integer",
                setting["enum"]?.AsArray().Select(choice => choice!.GetValue<string>()).ToArray() ?? [],
                !required.Contains(pair.Key), setting["multipleOf"]?.GetValue<double>());
        });
    }
}
