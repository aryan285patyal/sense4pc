#include "StateReporter.h"
#include <iostream>
#include <string>

// One input frame per line. Keep the reporter alive across frames and pass its packets straight to GameEventCodec.
int main()
{
    StateReporter reporter;
    std::uint64_t now;
    std::string player;
    while (std::cin >> now >> player) {
        std::optional<bool> inVehicle;
        if (player != "outside")
            inVehicle = player == "vehicle";
        reporter.tick(now, inVehicle, [](std::string_view packet) {
            std::cout << packet << '\t';
        });
        std::cout << std::endl;
    }
}
