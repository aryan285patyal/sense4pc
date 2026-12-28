#include "StateReporter.h"
#include <iostream>
#include <sstream>
#include <string>

// One input frame per line. Keep the reporter alive across frames and pass its packets straight to GameEventCodec.
int main()
{
    StateReporter reporter;
    std::string line;
    while (std::getline(std::cin, line)) {
        std::istringstream input(line);
        std::uint64_t now;
        std::string player;
        std::uint32_t group = 0;
        bool shooting = false;
        std::uint32_t ammo = 0;
        if (!(input >> now >> player))
            return 1;
        input >> group >> shooting >> ammo;
        std::optional<PlayerState> state;
        if (player != "outside")
            state = PlayerState{player == "vehicle", group, shooting, ammo};
        reporter.tick(now, state, [](std::string_view packet) {
            std::cout << packet << '\t';
        });
        std::cout << std::endl;
    }
}
