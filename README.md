# Ben 10: Alien Force (PS2) for PC

An unofficial PC version of *Ben 10: Alien Force* for the PlayStation 2, made by static recompilation: the game's own code is
translated to C++ and built as a Windows program.

This repository holds the changes made for this game and a script that puts everything together. **There are no game files and no ready-made
download here. You need a disc image made from your own copy** of the US version (SLUS-21815).

It is built on [ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp), which does the hard part. Alien Force already
ran on it at 30 FPS. The work here is what comes on top.

## The wish list

| Wanted | Status | Where it stands |
|---|---|---|
| **Key rebinding** | Built into the engine, not tested here | Press F1 in the game and choose *Change keys*, or edit `keys.ini`. It covers keyboard, mouse and controllers. |
| **Above 60 FPS** | Works at 120 FPS as far as tested | Game speed, jump height and films match the original in the first level. It averages 120 FPS from startup through the first two fights, and the slowest 1% of frames in those fights ran at 115 to 118 FPS. |
| **Proper widescreen** | Mostly done | The 3D view, HUD, menus, text and films have the right shape in 16:9. The title art and the pause background are still stretched. |
| **Achievements** | Early test version | 9 achievements for level 1 unlock at the right moment in scripted tests. The setup script does not include them yet, and they are not in RecompLauncher or RetroAchievements. |

## What has been tested

- From power-on through the logos, films, title screen and menus into the first level and its first two fights.
- Saving, including quitting right after a save and a crash during play.
- Everything ran on one Windows 11 PC.

**Not tested yet:** the rest of the game, most alien forms, bosses, two players, real controllers, long sessions, and a
screen running at 120 Hz. Expect problems there.
The game has not been played through.

## Set it up

You need Windows 10 or 11 (64-bit), [Git for Windows](https://git-scm.com/download/win), your own disc image as an `.iso`, and an
internet connection.

1. Press **Code**, then **Download ZIP**, and unpack it into a short folder such as `C:\Ben10`.
2. Open PowerShell in that folder and run this with the path of your disc image:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\setup.ps1 -Iso "C:\Games\Ben 10 Alien Force.iso"
   ```

3. When it is done, double-click `Play 120 FPS Widescreen.bat`.

The script downloads the engine, its build tools (about 312 MB) and PCSX2's widescreen patch, then builds the game. For 60 FPS add
`-Version 60`, and for 120 FPS without the HUD, menu and film fixes add `-Version 120`.

> The script is new. Fetching and patching the engine and applying the game patches have been tested, and the patched game program
> matches the working builds exactly. Downloading the tools and doing a complete build from an empty folder has not been tested yet.

Good to know:

- Set your monitor to 120 Hz in Windows, or half of the frames are never shown.
- The widescreen version draws at 3x resolution with PCSX2's renderer on Direct3D 12. If your graphics card struggles, lower the resolution
  in the F1 menu, or set `scale` in `engine\games\ben10-120-wide\keys.ini`.
- When the game says the memory card is unformatted, choose *Format*. Each version has its own memory card.
- F1 opens the quick menu, F5 saves, F8 loads and F11 is full screen.

## How it works

The PS2 game waits for two screen refreshes per frame, which gives 30 FPS, and moves the world by a fixed step each time. The patches
use the game's own one-refresh mode, set the step for 120 updates a second, and give the engine a 120 Hz screen refresh. Sound,
timers and the controller keep the console's time, so nothing speeds up. The measurements and addresses are in
[docs/technical-notes.md](docs/technical-notes.md).

| Folder | What is in it |
|---|---|
| `engine-patches/` | the engine changes: `refresh-120.patch` adds `--refresh 120`, `faster.patch` removes slowdowns and freezes while saving |
| `game-patches/` | the 60 and 120 FPS patches, the widescreen patch for HUD, menus and films, the script that writes it, and the picture settings |
| `experimental/achievements/` | the achievements test: code, draft list and how it connects |
| `docs/` | technical notes |

## No game files

This repository contains no disc image, game program, extracted files, recompiled code, builds, saves or screenshots, and none will be
added. Please don't ask for them or post them here. What you build from your disc contains the game's code, so keep it to yourself.

## Credits and license

- [ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp) by exoteric33 and contributors, which started from
  [ps2-web-recomp](https://github.com/snuri00/ps2-web-recomp) by Samir Nuri and includes
  [PCSX2](https://github.com/PCSX2/pcsx2)'s graphics code (Copyright PCSX2 Dev Team, GPL-3.0-or-later). The widescreen version draws with that
  renderer, and `faster.patch` changes a small part of it.
- The 16:9 patch for the 3D view is by Sergx12, from [PCSX2's patch collection](https://github.com/PCSX2/pcsx2_patches). It is
  downloaded during setup and not included here.
- [Recomp Achievements](https://github.com/elripalda/RecompAchievements) by Ripalda, used by the achievements test and not included here.

GPL-3.0-or-later, like the engine. See [LICENSE](LICENSE) and [NOTICE.txt](NOTICE.txt).

This is a fan project. It is not affiliated with or endorsed by Cartoon Network, D3 Publisher, Sony or anyone else who holds rights to
the game.
