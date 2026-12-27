#include "achievements.hpp"

#include <array>
#include <chrono>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <sstream>
#include <string>
#include <vector>

#include "ps2/memory.hpp"
#include "ps2/system.hpp"
#include "rl_achievements.h"

namespace ps2::host {
namespace {

// PS2 addresses as rcheevos has them (rc_consoleinfo.c): main memory 0x00000000..0x01FFFFFF, scratchpad 0x02000000..0x02003FFF.
std::uint32_t read_console(std::uint32_t address, std::uint8_t *out, std::uint32_t n, void *) {
    constexpr std::uint32_t kSpr = 0x02000000u, kSprSize = 0x4000u;
    if (address < kRamSize && n <= kRamSize - address) {
        std::memcpy(out, g_ram + address, n);
        return n;
    }
    if (address >= kSpr && address - kSpr < kSprSize && n <= kSprSize - (address - kSpr)) {
        std::memcpy(out, g_spr + (address - kSpr), n);
        return n;
    }
    return 0;
}

std::uint32_t word(std::uint32_t address) {
    std::uint32_t v = 0;
    if (address < 0x100000u) return 0;  // no object lives below the program: an empty pointer
    read_console(address, reinterpret_cast<std::uint8_t *>(&v), 4, nullptr);
    return v;
}

// PS2_WATCH=<file>, for finding and checking values: each line "name address [offset...]" (hex) follows pointers like a rule's
// AddAddress does; every change is logged with the frame, counted 60 a second.
struct Watch {
    std::string name;
    std::vector<std::uint32_t> path;
    std::uint32_t last = 0;
    bool seen = false;
};
std::vector<Watch> g_watches;
std::uint64_t g_frame = 0;

void load_watches() {
    const char *path = std::getenv("PS2_WATCH");
    if (!path) return;
    std::ifstream in(path);
    for (std::string line; std::getline(in, line);) {
        std::istringstream s(line);
        Watch w;
        if (!(s >> w.name) || w.name[0] == '#') continue;
        for (std::string t; s >> t;) w.path.push_back(static_cast<std::uint32_t>(std::strtoul(t.c_str(), nullptr, 16)));
        if (!w.path.empty()) g_watches.push_back(std::move(w));
    }
}

void watch() {
    for (Watch &w : g_watches) {
        std::uint32_t v = word(w.path[0]);
        for (std::size_t i = 1; i < w.path.size(); ++i) v = v ? word(v + w.path[i]) : 0;
        if (w.seen && v == w.last) continue;
        float f;
        std::memcpy(&f, &v, 4);
        std::fprintf(stderr, "[watch] %llu %s %08X (%.4g)\n", static_cast<unsigned long long>(g_frame), w.name.c_str(), v, static_cast<double>(f));
        w.last = v;
        w.seen = true;
    }
}

// The game's own cheats (Bonus Content, Enter Code). The live table GS_Secrets, five floats that are 0 or 1: InfiniteAliens,
// Invincibility, AllCombos, AllAliens, LevelLord. The word before the values is their number.
constexpr std::uint32_t kSecrets = 0x8A8D58u;

void check_cheats() {
    static bool told = false;
    if (told || word(kSecrets - 4) != 5) return;
    for (std::uint32_t i = 0; i < 5; ++i)
        if (word(kSecrets + 4 * i)) {
            told = true;
            rl_ach_casual("cheats");
            return;
        }
}

// PS2_TEST_CHEAT=<0..4>[:from frame]: turns one of those cheats on, so that scripted tests can get through a level.
void test_cheat() {
    static const char *const which = std::getenv("PS2_TEST_CHEAT");
    static const char *const from = which ? std::strchr(which, ':') : nullptr;
    if (!which || (from && g_frame < std::strtoull(from + 1, nullptr, 10)) || word(kSecrets - 4) != 5) return;
    const float on = 1.0f;
    std::memcpy(g_ram + kSecrets + 4 * (std::strtoul(which, nullptr, 10) % 5), &on, 4);
}

// A profile was loaded: the game fills its live progress table (GS_Profiles .. GS_Trk_Lvl_SecLoc, everything a save holds) all at
// once from a menu. Play changes it only while the camera follows a character, so a change without one is a load (or a new or
// reset profile). The options, changed in menus, are left out.
void check_save_loaded() {
    constexpr std::uint32_t kTable = 0x8A87F0u, kEnd = 0x8A8DACu, kOptions = 0x8A87F8u, kOptionsEnd = 0x8A8810u;
    static std::array<std::uint8_t, kEnd - kTable> before;
    static bool have = false;
    if (word(kSecrets - 4) != 5 || word(0x8A8D44u) != 3) return;  // the table is not there yet
    const std::uint8_t *const now = g_ram + kTable;
    // in three pieces: around the options, and up to the cheats, which have their own check; then what follows the cheats
    const auto differs = [&](std::uint32_t from, std::uint32_t to) { return std::memcmp(now + (from - kTable), before.data() + (from - kTable), to - from) != 0; };
    const bool changed = differs(kTable, kOptions) || differs(kOptionsEnd, kSecrets) || differs(kSecrets + 5 * 4, kEnd);
    if (have && !changed) return;
    if (have) {
        const std::uint32_t camera = word(0x508FC4u), followed = camera ? word(camera + 0x218) : 0;
        if (!followed || word(followed + 8) != 0x5F524843u) rl_ach_save_loaded();  // "CHR_"
    }
    std::memcpy(before.data(), now, before.size());
    have = true;
}

// What the step below costs, told at the end of the run with PS2_ACH_TIME=1.
double g_us = 0, g_us_max = 0;
std::uint64_t g_over = 0;

void frame() {
    ++g_frame;
    const auto start = std::chrono::steady_clock::now();
    if (!g_watches.empty()) watch();
    test_cheat();
    check_cheats();
    check_save_loaded();
    rl_ach_frame();
    const double us = std::chrono::duration<double, std::micro>(std::chrono::steady_clock::now() - start).count();
    g_us += us;
    if (us > g_us_max) g_us_max = us;
    if (us > 300) ++g_over;
}

}  // namespace

void achievements_start() {
    load_watches();
    rl_ach_set_info("ben-10-alien-force", "0.1");
    rl_ach_init("ps2", read_console, nullptr);
    g_options.on_console_frame = frame;
    g_options.on_state_loaded = [] { rl_ach_casual("save_state"); };
}

void achievements_stop() {
    if (std::getenv("PS2_ACH_TIME") && g_frame)
        std::fprintf(stderr, "[ach] %llu steps, %.1f us each, longest %.0f us, over 300 us: %llu\n", static_cast<unsigned long long>(g_frame), g_us / static_cast<double>(g_frame), g_us_max, static_cast<unsigned long long>(g_over));
    g_options.on_console_frame = {};
    g_options.on_state_loaded = {};
    rl_ach_shutdown();
}

}  // namespace ps2::host
