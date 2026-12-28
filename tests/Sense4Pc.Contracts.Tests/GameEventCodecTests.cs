using System.Text;

namespace Sense4Pc.Contracts.Tests;

public class GameEventCodecTests
{
    private static DecodeResult Decode(string json) => GameEventCodec.Decode(Encoding.UTF8.GetBytes(json));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    public void Wanted_level_round_trips_as_a_star_count(int stars)
    {
        var json = $$"""{"schemaVersion":1,"type":"wantedLevel","stars":{{stars}}}""";
        var wanted = new WantedLevel(stars);
        Assert.Equal(json, Encoding.UTF8.GetString(GameEventCodec.Encode(wanted)));
        Assert.Equal(wanted, Decode(json).GameEvent);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("6")]
    [InlineData("2.5")]
    [InlineData("null")]
    public void Rejects_an_invalid_wanted_level(string stars)
    {
        var result = Decode($$"""{"schemaVersion":1,"type":"wantedLevel","stars":{{stars}}}""");
        Assert.False(result.IsSuccess);
        Assert.Contains("wantedLevel", result.Error);
    }

    [Fact]
    public void Decodes_an_equipped_weapon_State()
    {
        var result = Decode("""{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}""");

        Assert.True(result.IsSuccess);
        Assert.Equal(new EquippedWeapon(WeaponClass.Pistol), result.GameEvent);
    }

    [Fact]
    public void Decodes_a_weapon_fired_Moment()
    {
        var result = Decode("""{"schemaVersion":1,"type":"weaponFired","weaponClass":"rifle"}""");

        Assert.Equal(new WeaponFired(WeaponClass.Rifle), result.GameEvent);
        Assert.IsAssignableFrom<Moment>(result.GameEvent);
    }

    [Fact]
    public void Decodes_a_vehicle_telemetry_State()
    {
        var result = Decode("""{"schemaVersion":1,"type":"vehicleTelemetry","rpm":0.75}""");

        Assert.Equal(new VehicleTelemetry(0.75), result.GameEvent);
        Assert.IsAssignableFrom<State>(result.GameEvent);
    }

    [Fact]
    public void Decodes_on_foot_and_in_vehicle_States()
    {
        Assert.Equal(new PlayerOnFoot(), Decode("""{"schemaVersion":1,"type":"playerOnFoot"}""").GameEvent);
        Assert.Equal(new PlayerInVehicle(), Decode("""{"schemaVersion":1,"type":"playerInVehicle"}""").GameEvent);
        Assert.IsAssignableFrom<State>(new PlayerOnFoot());
        Assert.IsAssignableFrom<State>(new PlayerInVehicle());
    }

    [Theory]
    [InlineData("""{"schemaVersion":1,"type":"weaponFired"}""", "weaponFired")]
    [InlineData("""{"schemaVersion":2,"type":"equippedWeapon","weaponClass":"pistol"}""", "schemaVersion")]
    [InlineData("""{"type":"equippedWeapon","weaponClass":"pistol"}""", "schemaVersion")]
    [InlineData("""{"schemaVersion":"1","type":"equippedWeapon","weaponClass":"pistol"}""", "schemaVersion")]
    [InlineData("""{"schemaVersion":1,"type":"teleported"}""", "teleported")]
    [InlineData("""{"schemaVersion":1,"weaponClass":"pistol"}""", "type")]
    [InlineData("""{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"bazooka"}""", "equippedWeapon")]
    [InlineData("""{"schemaVersion":1,"type":"equippedWeapon"}""", "equippedWeapon")]
    [InlineData("""{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol""", "JSON")]
    [InlineData("""{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}garbage""", "JSON")]
    [InlineData("""[1,2,3]""", "JSON object")]
    [InlineData("", "JSON")]
    public void Rejects_a_bad_packet_with_a_reason(string json, string reasonMentions)
    {
        var result = Decode(json);

        Assert.False(result.IsSuccess);
        Assert.Null(result.GameEvent);
        Assert.Contains(reasonMentions, result.Error);
    }

    public static TheoryData<GameEvent, string> WireForms => new()
    {
        { new EquippedWeapon(WeaponClass.Rifle), """{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"rifle"}""" },
        { new EquippedWeapon(WeaponClass.Heavy), """{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"heavy"}""" },
        { new WeaponFired(WeaponClass.Shotgun), """{"schemaVersion":1,"type":"weaponFired","weaponClass":"shotgun"}""" },
        { new VehicleTelemetry(0.75), """{"schemaVersion":1,"type":"vehicleTelemetry","rpm":0.75}""" },
        { new VehicleTelemetry(1), """{"schemaVersion":1,"type":"vehicleTelemetry","rpm":1}""" },
        { new PlayerOnFoot(), """{"schemaVersion":1,"type":"playerOnFoot"}""" },
        { new PlayerInVehicle(), """{"schemaVersion":1,"type":"playerInVehicle"}""" },
    };

    [Fact]
    public void Encodes_numbers_the_same_in_every_language()
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new("de-DE");
        try
        {
            Assert.Contains("\"rpm\":0.75}", Encoding.UTF8.GetString(GameEventCodec.Encode(new VehicleTelemetry(0.75))));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Refuses_to_encode_a_number_JSON_cannot_hold()
    {
        Assert.Throws<ArgumentException>(() => GameEventCodec.Encode(new VehicleTelemetry(double.NaN)));
    }

    [Theory]
    [MemberData(nameof(WireForms))]
    public void Encodes_the_documented_wire_form(GameEvent gameEvent, string json)
    {
        Assert.Equal(json, Encoding.UTF8.GetString(GameEventCodec.Encode(gameEvent)));
        Assert.Equal(gameEvent, Decode(json).GameEvent);
    }

    [Fact]
    public void Rejects_non_UTF8_garbage()
    {
        var result = GameEventCodec.Decode(new byte[] { 0xFF, 0xFE, 0x00, 0x12 });

        Assert.False(result.IsSuccess);
    }
}
