# Achievements test (experimental)

A local test of [Recomp Achievements](https://github.com/elripalda/RecompAchievements) in Ben 10: Alien Force. It runs in the library's
Test Mode: no launcher, no account and no network. It covers level 1 only, and nothing has been submitted anywhere.

| File | What it is |
|---|---|
| `ben10-draft.json` | the draft list, 9 achievements |
| `make-list.py` | writes that list |
| `achievements.cpp`, `achievements.hpp` | the code added to the engine's `host` folder |
| `achievements.patch` | the changes to existing engine files, on top of both patches in `engine-patches` |

The library is not included. The build expects it in the engine's `third_party/rl-achievements`; the version used was commit
`493eca89f4951a6055008bcdba83e00ed39aeae5`. `RL_ACH_TEST` names the list and `RL_ACH_TEST_LOG` the log file.
`setup.ps1` does not build this version yet.

Speed: in 4 pairs of runs per renderer, achievements on or off made no difference beyond the normal variation between runs.

## How it is connected
- `rl_ach_init("ps2")` with a bounds-checked reader: main memory 0x00000000-0x01FFFFFF, scratchpad 0x02000000-0x02003FFF, the same as rcheevos.
- `rl_ach_frame()` runs on the emulation thread at the console's vertical blank, 59.94 times a second at every refresh rate.
- `rl_ach_save_loaded()`: when the live progress table changes while no character is on screen. Seen exactly once per profile load, never at startup.
  It would also be sent for a new or reset profile. It is not sent when the loaded profile is identical to what is already in memory.
- `rl_ach_casual("save_state")` on quick loads and state loads, `rl_ach_casual("cheats")` when one of the game's own five cheats is on.

## Confirmed values
All are 32-bit floats unless noted. "->" follows a pointer. Each was seen changing at the matching moment on screen.

| Value | Where | How it was confirmed |
|---|---|---|
| Omnitrix Points (XP) | 0x8A8D4C | +1 per orb collected; 6 per knight; 48 after 8 knights plus 6 from the first |
| The character being played | [0x508FC4] -> +0x218 (pointer); its name at +8 starts with `CHR_` | follows every transformation, empty in menus, comes back after "Continue"; level 1 only (see below) |
| Health (Stamina) | character -> +0x1FC -> +0 -> +0x78 | 100, minus 10 or 20 per hit, up with DNAde |
| Defeated | character -> +0x1FC -> +0 -> +0x80 | 1 when health reaches 0, before the "Defeated!" screen |
| Alien form | character -> +0x1FC -> +0xC -> +0x3C | 0 Ben, 1 Swampfire, 2 Big Chill (others not tried) |
| Alien selected | character -> +0x1FC -> +0xC -> +0x1C | changes with L2 |
| Combo hits | character -> +0x1FC -> +0xC -> +0x20 | equal to the number on screen |
| First fight: enemies defeated / won | [0x50B28C] -> +0x1FC -> +0 -> +0x3C / +0x6C | 1 knight, then 1 = won |
| Second fight: enemies defeated / won | [0x50AC10] -> the same offsets | counts 1 to 8, then 1 = won; back to 0 after "Continue" |
| Profile not loaded yet | 0x8A87F4 | 1 at startup, 0 after loading a profile |

The level objects (0x508FC4, 0x50B28C, 0x50AC10) have a number that differs in every session at +0x30, so rules check the object's **name**.
Those slots are for level 1. Other levels need their own.

## Named by the game, but NOT confirmed (never seen changing)
Current level (experience) 0x8A8D48, story progress 0x8A87F0 (went 0 to 1 with the profile load only), aliens unlocked 0x8A8814..,
Ben's moves unlocked 0x8A88A0.., Plumber Badges 0x8A8BF4, Alien Tech Boosts 0x8A8BA8, Chrono Boosts 0x8A8C40, secret areas 0x8A8C8C
(each: total found, total, then found/total for levels 1 to 8), level difficulty records 0x8A8CD8..

## Ideas that need values from later in the game
- Finish level 1, each later level, and the whole story
- Reach a new experience level; learn every move of one character
- Find both Plumber Badges / the Alien Tech Boost / the Chrono Boost of a level; find all of them
- Find a secret area; find all nine
- Unlock Spidermonkey, Jetray, Humungousaur; win a fight as each one; win as Gwen and as Kevin
- Beat a boss without being defeated
- Win a fight without losing health (health jumps for one frame while transforming, so this needs a careful rule)

## What the tests did
| Achievement | Fired in | From power-on |
|---|---|---|
| 1 Pier Review, 2 Try This On for Size, 3 Not Quite Myself | first fight | yes, at 60 and at 120 FPS, within one frame of each other |
| 4 Quick Change, 5 Lucky Seven, 8 Close Call | first fight | from a saved state only |
| 6 Pocketful of Points, 7 Knight Shift, 9 Second Wind | second fight | from a saved state only, with the game's own invincibility cheat so the script could win |

30 FPS was not tested. Nothing fired at startup, in the menus, or when a profile or a state was loaded, and no rule was marked PROBLEM.
