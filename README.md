# Ben 10: Alien Force (PS2) for PC

<a href="https://recomplauncher.com"><picture><source media="(prefers-color-scheme: dark)" srcset="https://recomplauncher.com/assets/press/launcher/badge-light.svg"><img alt="Get it on RecompLauncher" src="https://recomplauncher.com/assets/press/launcher/badge-dark.svg" height="48"></picture></a>

An unofficial PC version of *Ben 10: Alien Force* for the PlayStation 2, made by static recompilation: the game's own code is
translated to C++ and built as a Windows program.

This repository holds the changes made for this game and an app that puts everything together on your PC. **There are no game files here or
in the download. You need a disc image made from your own copy** of the US version (SLUS-21815).

It is built on [ps2-native-recomp](https://github.com/exoteric33/ps2-native-recomp), which does the hard part. Alien Force already
ran on it at 30 FPS. The work here is what comes on top.

## The wish list

| Wanted | Status | Where it stands |
|---|---|---|
| **Key rebinding** | Built into the engine, not tested here | Press F1 in the game and choose *Change keys*, or edit `keys.ini`. It covers keyboard, mouse and controllers. |
| **Above 60 FPS** | Works at 120 FPS as far as tested | Game speed, jump height and films match the original in the first level, and so do the camera at the tree stumps and how fast the Omnitrix drains. It averages 120 FPS from startup through the first two fights, and the slowest 1% of frames in those fights ran at 115 to 118 FPS. |
| **Proper widescreen** | Mostly done | The 3D view, HUD, menus, text and films have the right shape in 16:9. The title art and the pause background are still stretched. |
| **Achievements** | Early test version | 9 achievements for level 1 unlock at the right moment in scripted tests. The installer does not include them yet, and they are not in RecompLauncher or RetroAchievements. |

## What has been tested

- From power-on through the logos, films, title screen and menus into the first level and its first two fights.
- Saving, including quitting right after a save and a crash during play.
- Installing with the app from an empty folder (about 3 minutes on a 12-core PC), stopping and going on, and starting the game from it.
- Everything ran on one Windows 11 PC.

**Not tested yet:** the rest of the game, most alien forms, bosses, two players, real controllers, long sessions, and a
screen running at 120 Hz. Expect problems there.
The game has not been played through.

## Install it

You need Windows 10 (version 1903 or later) or 11, 64-bit, 4 GB of free space (the installed game takes about 1.5 GB), an internet connection, and a disc image (`.iso` or `.chd`) made
from your own US copy of the game. A `.chd` needs 8 GB, because it is unpacked into the game's folder.

### With a game launcher

[RecompLauncher](https://recomplauncher.com) and [Quiver](https://quiverlauncher.com) can install the game, start it and keep it up to date. They use
`Ben10AlienForceRecomp-...-Windows-x64.zip` from the [releases](https://github.com/flyingpengz/FullForcePort/releases/latest): choose your disc image once,
wait while the game is built, and press Play. After an update it is built again by itself when the update changed the game. Resolution, HD textures, button icons, sound
and (in RecompLauncher) keys can be changed on the game's page.

Saves, settings and the built game are in the `recompdata` folder inside the game's folder. To bring your saves from an earlier install, copy its
`engine\games\ben10-120-wide\ben10.ps2` to `recompdata\engine\games\ben10-120-wide` before you play.
Only Windows is tested; on Linux through Proton it has not been tried.

### With the setup app

1. Download **Ben 10 Setup.exe** from the [latest release](https://github.com/flyingpengz/FullForcePort/releases/latest) and open it.
2. Press **Browse** and choose your disc image. The app checks right away that it is the right version.
3. Press **Install** and wait a few minutes. The app downloads what it needs (about 380 MB) and builds the game on your PC.
4. Press **Play**. Next time, use the *Ben 10 Alien Force* shortcut on your desktop.

Nothing else has to be installed, and it needs no administrator rights.

**Windows may say "Windows protected your PC".** It does that for apps that few people have downloaded and that are not signed with a paid
certificate, and this one is neither known nor signed. *More info*, then *Run anyway* opens it. If you would rather check first, the
app's source is in [`app/`](app), and GitHub builds the download from it in the open, under the *Actions* tab.

Good to know:

- When the game says the memory card is unformatted, choose *Format*.
- F1 opens the quick menu, F5 saves, F8 loads and F11 is full screen.
- Set your monitor to 120 Hz in Windows, or half of the frames are never shown.
- The game draws at 3x resolution with PCSX2's renderer on Direct3D 12. If your graphics card struggles, lower the resolution in the F1 menu.
- If your disc image is on another drive than the game, keep it there: the game reads it while you play.
- A new version: download the app again, choose the same folder and press **Install**. It updates the game and keeps your saves.
- Another folder: install again there. Saves from `C:\Games\Ben 10 Alien Force` are copied over; from anywhere else, copy
  `engine\games\ben10-120-wide\ben10.ps2` yourself. Then delete the old folder.
- To remove the game, delete its folder (*Open folder* in the app shows it) and the shortcut. Your saves are in there too, in
  `engine\games\ben10-120-wide`.

### HD textures and button icons

Both are optional, and can be switched in the app before you press Play, or on the game's page in RecompLauncher.

- **HD textures.** Atreus171 makes [an HD texture pack](https://github.com/Atreus171/Ben10-Alien-Force-PS2-HD-Textures) for this game. It is not part of this project and not
  included here. Download its `.zip` from the [pack's releases](https://github.com/Atreus171/Ben10-Alien-Force-PS2-HD-Textures/releases) (1.1 GB), then press **Choose pack...** in
  the app, or choose it in the launcher's setup of the game. Version 0.3 covers the HUD, the menus and levels 1 to 3, and the start of level 4. The rest keeps the
  original textures. On our test PC (RTX 4060, Ryzen 9 3900X, 3x resolution) the game ran at 120 FPS with the pack, the same as without it. Slower PCs are not tested.
- **Button icons.** The game can show Xbox buttons instead of PlayStation ones. *Match my controller* uses Xbox icons unless a PlayStation or Nintendo controller is
  connected, and PlayStation icons when there is no controller. The app draws the Xbox icons itself.

The F1 menu's *Texture pack* line switches both off and on while you play.

<details>
<summary>For developers: the setup script</summary>

`setup.ps1` does the same from a command line and can also build the other versions: `-Version 60`, or `-Version 120` for 120 FPS without the
HUD, menu and film fixes. It needs [Git for Windows](https://git-scm.com/download/win).

```powershell
powershell -ExecutionPolicy Bypass -File .\setup.ps1 -Iso "C:\Games\Ben 10 Alien Force.iso"
```

The `120` and `60` versions have not been built with this script yet. To make the app itself, run `bash app/build.sh` in Git Bash, and
`bash app/package.sh <version>` for the zip. Without its window the app takes `--prepare --game <disc image> --data <folder>` to install or update, and
`--play --data <folder>` to start the game. `--textures <.zip>` after `--prepare` adds a texture pack. `setup.ps1` has no texture or icon options.

</details>

## How it works

The PS2 game waits for two screen refreshes per frame, which gives 30 FPS, and moves the world by a fixed step each time. The patches
use the game's own one-refresh mode, set the step for 120 updates a second, and give the engine a 120 Hz screen refresh. Sound,
timers and the controller keep the console's time, so nothing speeds up. The measurements and addresses are in
[docs/technical-notes.md](docs/technical-notes.md).

| Folder | What is in it |
|---|---|
| `app/` | the Windows app that installs and starts the game, and the script that makes the zip for launchers |
| `recomplauncher.json` | tells game launchers how to install, start and set up the game; written by `app/make-manifest.py` |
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
- The optional [HD texture pack](https://github.com/Atreus171/Ben10-Alien-Force-PS2-HD-Textures) is by Atreus171. Players download it from there.
- [Recomp Achievements](https://github.com/elripalda/RecompAchievements) by Ripalda, used by the achievements test and not included here.

GPL-3.0-or-later, like the engine. See [LICENSE](LICENSE) and [NOTICE.txt](NOTICE.txt).

This is a fan project. It is not affiliated with or endorsed by Cartoon Network, D3 Publisher, Sony or anyone else who holds rights to
the game.
