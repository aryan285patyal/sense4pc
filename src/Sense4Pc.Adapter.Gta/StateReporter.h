#pragma once

#include <cstdint>
#include <optional>
#include <string_view>

class StateReporter {
    std::optional<bool> previousVehicle;
    static constexpr std::uint64_t intervalMs = 100;
    std::uint64_t nextRepeat = 0;

public:
    template<class Send>
    void tick(std::uint64_t now, std::optional<bool> inVehicle, Send send)
    {
        if (!inVehicle.has_value())
            return;

        // Keep the original cadence across late frames, but skip missed intervals after a pause.
        if (now >= nextRepeat)
            nextRepeat = (now - nextRepeat < intervalMs ? nextRepeat : now) + intervalMs;
        else if (previousVehicle == inVehicle)
            return;

        previousVehicle = inVehicle;
        send(*inVehicle ? R"({"schemaVersion":1,"type":"playerInVehicle"})"
                        : R"({"schemaVersion":1,"type":"playerOnFoot"})");
    }
};
