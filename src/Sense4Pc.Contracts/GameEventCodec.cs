#if NET
using System.Text.Json;
using System.Text.Json.Serialization;
#endif

namespace Sense4Pc.Contracts;

#if NET
/// <summary>Outcome of decoding one packet: a Game Event, or the reason it was rejected.</summary>
public sealed record DecodeResult
{
    private DecodeResult(GameEvent? gameEvent, string? error) => (GameEvent, Error) = (gameEvent, error);

    public GameEvent? GameEvent { get; }
    public string? Error { get; }
    public bool IsSuccess => GameEvent is not null;

    public static DecodeResult Success(GameEvent gameEvent) => new(gameEvent, null);
    public static DecodeResult Failure(string error) => new(null, error);
}
#endif

/// <summary>
/// Converts Game Events to and from their wire form: a flat JSON object carrying
/// <c>schemaVersion</c> and a <c>type</c> discriminator next to the event's own fields (ADR 0004).
/// </summary>
/// <remarks>Decoding needs System.Text.Json, so only the .NET build has it. Game Adapters only encode.</remarks>
public static partial class GameEventCodec
{
    /// <summary>The only wire schema version this build understands.</summary>
    public const int SchemaVersion = 1;

    /// <summary>Localhost UDP port the App listens on for Game Events.</summary>
    public const int DefaultPort = 49650;

#if NET
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        RespectRequiredConstructorParameters = true,
    };
#endif

    /// <summary>Every Game Event type, by its <c>type</c> name on the wire.</summary>
    public static IReadOnlyDictionary<string, Type> EventTypes => TypesByName;

    private static readonly Dictionary<string, Type> TypesByName = new()
    {
        ["equippedWeapon"] = typeof(EquippedWeapon),
        ["weaponFired"] = typeof(WeaponFired),
        ["vehicleTelemetry"] = typeof(VehicleTelemetry),
        ["playerOnFoot"] = typeof(PlayerOnFoot),
        ["playerInVehicle"] = typeof(PlayerInVehicle),
        ["wantedLevel"] = typeof(WantedLevel),
    };

    private static readonly Dictionary<Type, string> NamesByType =
        TypesByName.ToDictionary(pair => pair.Value, pair => pair.Key);

#if NET
    public static DecodeResult Decode(ReadOnlySpan<byte> packet)
    {
        JsonDocument document;
        try
        {
            // Parse (not ParseValue) so trailing bytes after the object are rejected.
            document = JsonDocument.Parse(packet.ToArray());
        }
        catch (JsonException ex)
        {
            return DecodeResult.Failure($"Not valid JSON: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return DecodeResult.Failure("Packet must be a JSON object.");

            if (!root.TryGetProperty("schemaVersion", out var version) || version.ValueKind != JsonValueKind.Number)
                return DecodeResult.Failure("Missing numeric schemaVersion.");
            if (!version.TryGetInt32(out var versionNumber) || versionNumber != SchemaVersion)
                return DecodeResult.Failure($"Unsupported schemaVersion {version.GetRawText()} (expected {SchemaVersion}).");

            if (!root.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
                return DecodeResult.Failure("Missing string type.");
            var typeName = typeElement.GetString()!;
            if (!TypesByName.TryGetValue(typeName, out var type))
                return DecodeResult.Failure($"Unknown Game Event type '{typeName}'.");

            try
            {
                var gameEvent = (GameEvent?)root.Deserialize(type, Options);
                return gameEvent is null
                    ? DecodeResult.Failure($"Empty {typeName} payload.")
                    : DecodeResult.Success(gameEvent);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
            {
                return DecodeResult.Failure($"Invalid {typeName} payload: {ex.Message}");
            }
        }
    }
#endif
}
