#include <winsock2.h>
#include <windows.h>
#include <bit>

#include "StateReporter.h"

namespace {
struct ScriptHook {
    void (*registerScript)(HMODULE, void (*)());
    void (*unregisterScript)(HMODULE);
    void (*wait)(DWORD);
    void (*init)(std::uint64_t);
    void (*push)(std::uint64_t);
    std::uint64_t* (*call)();

    // Script Hook V exports MSVC C++ names. Bind the HMODULE overload of scriptUnregister.
    bool bindExports(HMODULE module)
    {
        return bind(module, registerScript, "?scriptRegister@@YAXPEAUHINSTANCE__@@P6AXXZ@Z")
            && bind(module, unregisterScript, "?scriptUnregister@@YAXPEAUHINSTANCE__@@@Z")
            && bind(module, wait, "?scriptWait@@YAXK@Z")
            && bind(module, init, "?nativeInit@@YAX_K@Z")
            && bind(module, push, "?nativePush64@@YAX_K@Z")
            && bind(module, call, "?nativeCall@@YAPEA_KXZ");
    }

    template<class Function>
    static bool bind(HMODULE module, Function& function, const char* name)
    {
        function = std::bit_cast<Function>(GetProcAddress(module, name));
        return function != nullptr;
    }

    template<class... Args>
    std::optional<std::uint32_t> read(std::uint64_t hash, Args... args) const
    {
        init(hash);
        (push(args), ...);
        auto result = call();
        if (!result)
            return std::nullopt;
        return static_cast<std::uint32_t>(*result);
    }
};

ScriptHook hook;
bool registered = false;

bool protectedSession()
{
    return GetModuleHandleW(L"BEClient_x64.dll") != nullptr;
}

// GTA V native IDs from https://github.com/alloc8or/gta5-nativedb-data
std::optional<PlayerState> readPlayer()
{
    if (protectedSession()
        || hook.read(0x10FAB35428CCC9D7) != 0    // NETWORK_IS_GAME_IN_PROGRESS
        || hook.read(0xCA97246103B63917) != 0    // NETWORK_IS_IN_SESSION
        || hook.read(0xD83C2B94E7508980) != 0    // NETWORK_IS_SESSION_ACTIVE
        || hook.read(0x10D0A8F259E93EC9) != 0    // GET_IS_LOADING_SCREEN_ACTIVE
        || hook.read(0xB0034A223497FFCB) != 0    // IS_PAUSE_MENU_ACTIVE
        || hook.read(0x5A859503B0C08678) != 1)   // IS_SCREEN_FADED_IN
        return std::nullopt;

    auto player = hook.read(0x4F8644AF03D0E0D6); // PLAYER_ID
    if (!player || hook.read(0x5E9564D8246B909A, *player) != 1) // IS_PLAYER_PLAYING
        return std::nullopt;

    auto ped = hook.read(0xD80958FC74E988A6); // PLAYER_PED_ID
    if (!ped || !*ped || hook.read(0x7239B21A38F536BA, *ped) != 1) // DOES_ENTITY_EXIST
        return std::nullopt;

    auto inVehicle = hook.read(0x997ABD671D25CA0B, *ped, 0); // IS_PED_IN_ANY_VEHICLE
    if (!inVehicle)
        return std::nullopt;
    std::uint32_t weapon = 0;
    // GET_CURRENT_PED_WEAPON writes the hash through its second argument.
    hook.read(0x3A87E44BB9A01D54, *ped, reinterpret_cast<std::uintptr_t>(&weapon), 1);
    auto group = hook.read(0xC3287EE3050FB74C, weapon); // GET_WEAPONTYPE_GROUP
    if (*inVehicle != 0)
        return PlayerState{true, group.value_or(0), false, 0};

    const bool shooting = hook.read(0x34616828CD07F1A1, *ped) == 1; // IS_PED_SHOOTING
    auto ammo = hook.read(0x015A522136D7F951, *ped, weapon); // GET_AMMO_IN_PED_WEAPON
    return PlayerState{false, group.value_or(0), shooting, ammo.value_or(0)};
}

void sendPacket(std::string_view packet)
{
    // Script Hook can discard a suspended script without unwinding it. Release Winsock
    // before yielding, outside DllMain. A failed send is covered by the next repeat.
    WSADATA data;
    if (WSAStartup(MAKEWORD(2, 2), &data) != 0)
        return;

    auto socket = ::socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    if (socket != INVALID_SOCKET) {
        u_long nonblocking = 1;
        if (ioctlsocket(socket, FIONBIO, &nonblocking) == 0) {
            sockaddr_in app{};
            app.sin_family = AF_INET;
            app.sin_port = htons(49650);
            app.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
            sendto(socket, packet.data(), static_cast<int>(packet.size()), 0,
                   reinterpret_cast<const sockaddr*>(&app), sizeof(app));
        }
        closesocket(socket);
    }
    WSACleanup();
}

void script()
{
    StateReporter reporter;
    while (true) {
        reporter.tick(GetTickCount64(), readPlayer(), sendPacket);
        hook.wait(0);
    }
}

void registerScript(HMODULE module, HMODULE scriptHook)
{
    if (!protectedSession() && hook.bindExports(scriptHook)) {
        hook.registerScript(module, script);
        registered = true;
    }
}

// When this is the only ASI, nothing else has loaded Script Hook V. Load it after
// DllMain returns, keeping the adapter alive until registration finishes.
DWORD WINAPI loadScriptHook(void* context)
{
    auto module = static_cast<HMODULE>(context);
    auto scriptHook = LoadLibraryExW(L"ScriptHookV.dll", nullptr, LOAD_LIBRARY_SEARCH_APPLICATION_DIR);
    if (scriptHook) {
        registerScript(module, scriptHook);
        if (!registered)
            FreeLibrary(scriptHook);
    }
    FreeLibraryAndExitThread(module, 0);
}
}

BOOL WINAPI DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH && !protectedSession()) {
        if (auto scriptHook = GetModuleHandleW(L"ScriptHookV.dll")) {
            registerScript(module, scriptHook);
        } else {
            HMODULE self;
            if (GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,
                                   reinterpret_cast<LPCWSTR>(module), &self)) {
                auto worker = CreateThread(nullptr, 0, loadScriptHook, self, 0, nullptr);
                if (worker)
                    CloseHandle(worker);
                else
                    FreeLibrary(self);
            }
        }
    } else if (reason == DLL_PROCESS_DETACH && registered) {
        hook.unregisterScript(module);
    }
    return TRUE;
}
