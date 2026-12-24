using System.Text;

namespace Sense4Pc.Contracts.Tests;

public class GameEventCodecTests
{
    private static DecodeResult Decode(string json) => GameEventCodec.Decode(Encoding.UTF8.GetBytes(json));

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
        { new PlayerOnFoot(), """{"schemaVersion":1,"type":"playerOnFoot"}""" },
        { new PlayerInVehicle(), """{"schemaVersion":1,"type":"playerInVehicle"}""" },
    };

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
