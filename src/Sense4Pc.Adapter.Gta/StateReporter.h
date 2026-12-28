#pragma once

#include <cstdint>
#include <optional>
#include <string_view>

struct PlayerState {
    bool inVehicle;
    std::uint32_t weaponGroup;
    bool shooting;
    std::uint32_t ammo;
};

class StateReporter {
    std::optional<bool> previousVehicle;
    std::string_view previousWeapon;
    bool wasShooting = false;
    std::uint32_t previousAmmo = 0;
    static constexpr std::uint64_t intervalMs = 100;
    std::uint64_t nextRepeat = 0;

public:
    template<class Send>
    void tick(std::uint64_t now, std::optional<PlayerState> player, Send send)
    {
        if (!player) {
            wasShooting = false;
            return;
        }

        // Keep the original cadence across late frames, but skip missed intervals after a pause.
        const bool repeat = now >= nextRepeat;
        if (repeat)
            nextRepeat = (now - nextRepeat < intervalMs ? nextRepeat : now) + intervalMs;

        if (repeat || previousVehicle != player->inVehicle) {
            previousVehicle = player->inVehicle;
            send(player->inVehicle ? R"({"schemaVersion":1,"type":"playerInVehicle"})"
                                   : R"({"schemaVersion":1,"type":"playerOnFoot"})");
        }

        const auto weapon = packetsFor(player->weaponGroup);
        if (repeat || weapon.equipped != previousWeapon) {
            previousWeapon = weapon.equipped;
            send(weapon.equipped);
        }

        // The shooting flag can span several frames. A second round spent while
        // it stays high is another shot, even without an intervening idle frame.
        const bool shooting = !player->inVehicle && player->shooting && !weapon.fired.empty();
        if (shooting && (!wasShooting || player->ammo < previousAmmo))
            send(weapon.fired);
        wasShooting = shooting;
        previousAmmo = player->ammo;
    }

private:
    struct WeaponPackets {
        std::string_view equipped;
        std::string_view fired;
    };

    static WeaponPackets packetsFor(std::uint32_t group)
    {
        switch (group) {
        case 3566412244: // GROUP_MELEE
            return {R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"melee"})", {}};
        case 416676503: // GROUP_PISTOL
        case 690389602: // GROUP_STUNGUN
            return {R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"})",
                    R"({"schemaVersion":1,"type":"weaponFired","weaponClass":"pistol"})"};
        case 3337201093: // GROUP_SMG
        case 970310034:  // GROUP_RIFLE
        case 1159398588: // GROUP_MG
        case 3082541095: // GROUP_SNIPER
            return {R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"rifle"})",
                    R"({"schemaVersion":1,"type":"weaponFired","weaponClass":"rifle"})"};
        case 860033945: // GROUP_SHOTGUN
            return {R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"shotgun"})",
                    R"({"schemaVersion":1,"type":"weaponFired","weaponClass":"shotgun"})"};
        case 2725924767: // GROUP_HEAVY
            return {R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"heavy"})",
                    R"({"schemaVersion":1,"type":"weaponFired","weaponClass":"heavy"})"};
        default:
            return {R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"none"})", {}};
        }
    }
};
