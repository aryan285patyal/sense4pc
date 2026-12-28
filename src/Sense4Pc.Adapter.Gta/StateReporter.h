#pragma once

#include <cstdint>
#include <optional>
#include <string_view>

struct PlayerState {
    bool inVehicle;
    std::uint32_t weaponGroup;
    std::uint32_t stars;
};

class StateReporter {
    std::optional<bool> previousVehicle;
    std::string_view previousWeapon;
    std::optional<std::uint32_t> previousStars;
    static constexpr std::uint64_t intervalMs = 100;
    std::uint64_t nextRepeat = 0;

public:
    template<class Send>
    void tick(std::uint64_t now, std::optional<PlayerState> player, Send send)
    {
        if (!player)
            return;

        // Keep the original cadence across late frames, but skip missed intervals after a pause.
        const bool repeat = now >= nextRepeat;
        if (repeat)
            nextRepeat = (now - nextRepeat < intervalMs ? nextRepeat : now) + intervalMs;

        if (repeat || previousVehicle != player->inVehicle) {
            previousVehicle = player->inVehicle;
            send(player->inVehicle ? R"({"schemaVersion":1,"type":"playerInVehicle"})"
                                   : R"({"schemaVersion":1,"type":"playerOnFoot"})");
        }

        const auto weapon = weaponPacket(player->weaponGroup);
        if (repeat || weapon != previousWeapon) {
            previousWeapon = weapon;
            send(weapon);
        }

        if (player->stars <= 5 && (repeat || previousStars != player->stars)) {
            previousStars = player->stars;
            char packet[] = R"({"schemaVersion":1,"type":"wantedLevel","stars":0})";
            packet[sizeof(packet) - 3] = static_cast<char>('0' + player->stars);
            send(std::string_view(packet));
        }
    }

private:
    static std::string_view weaponPacket(std::uint32_t group)
    {
        switch (group) {
        case 3566412244: // GROUP_MELEE
            return R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"melee"})";
        case 416676503: // GROUP_PISTOL
        case 690389602: // GROUP_STUNGUN
            return R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"})";
        case 3337201093: // GROUP_SMG
        case 970310034:  // GROUP_RIFLE
        case 1159398588: // GROUP_MG
        case 3082541095: // GROUP_SNIPER
            return R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"rifle"})";
        case 860033945: // GROUP_SHOTGUN
            return R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"shotgun"})";
        case 2725924767: // GROUP_HEAVY
            return R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"heavy"})";
        default:
            return R"({"schemaVersion":1,"type":"equippedWeapon","weaponClass":"none"})";
        }
    }
};
