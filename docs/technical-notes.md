# Technical notes: Ben 10: Alien Force (SLUS_218.15, CRC DB2DE310)

Engine: ps2-native-recomp at commit 8e7b63b. "Base" is the unpatched game at 30 FPS. Only the first level was measured.

## How the game keeps time
- Frame function `001E3050` calls the wait `001D9B30`.
- The wait: `001D9CC0` loads the display object `*(00473A30)`, `001D9CCC` reads its mode field (+8).
  Mode 0 = `001D9CE0` WaitSema and `001D9CE8` WaitSema (two vblanks, 30 FPS). Mode 1 = only the second (60 FPS).
  The semaphore is `*(004742EC)`, signalled by the vblank handler `001D92C8` (installed at `001D91F0`).
- Step setup `00116C08`: mode 0 stores 1/29.97 (double) in `00473A38` and 600/30 = 20 in `004DAC98`;
  mode 1 stores 1/59.94 and 600/60 = 10. The clock runs at 600 ticks a second (`00494FA4`).
- The constructor `00116498` sets mode 0 (`00116568`).
- It is a FIXED step per frame, not measured time. Global clock: `004E06D8`, advanced in `00138A78`.
- World update `0021C110` gives one scaled tick value (`004EC1A8`, = `004DAC98` x time scale `004743E4`) to all its subsystems:
  `0013BC78 00115A20 0023AED0 001FC350 00268440 00281900`.

## Measurements (same scripted input, first level)
| build | clock ticks/s | run left | jump height | jump time (refreshes) |
|---|---|---|---|---|
| base (30) | 600 | 3.469 | 0.689 | 30 |
| naive (one wait, old step) | 1200 | stopped by the car, about twice the speed | 0.689 | 15 |
| native60 (game's own mode 1) | 600 | 3.448 | 0.689 | 31 |

Smaller steps, at 60 updates a second: 5 ticks (120 FPS step) run 3.385, jump 0.689 in twice the frames: correct.
4 ticks (150 FPS step): Ben hangs at the top of the jump and never lands. Broken.

## Films
The film loop `001CDB28` shows one picture per call of `001E3050` (`001CDC40`), so mode 1 plays films too fast
(44.9 pictures/s over the intro, normal 29.6). `ben10-60fps.pnach` adds one vblank wait there: 29.8.

## 120 FPS
- Engine: `refresh-120.patch` (against commit 8e7b63b) adds `--refresh 60|120`, default 60. At 120 the EE/GS vertical blank runs at 119.88 Hz;
  line rate, timers, sound chip and the IOP's own vertical blank (controller driver) keep console time. Host pacing, film-active window, card write delay follow.
- Game: `ben10-120fps.pnach` = native 60 mode with 120 in `00116C1C`, 1/119.88 in `00116C2C`. Step 5 ticks.
- Films: the loop decodes for 500 scan lines (31.8 ms, timer) before it waits, so ONE extra vblank wait is right at 120 too (three gave 20 pictures/s).
- EE speed 100 % is enough in the first level: no late updates at 100, 200 or 300 %. PS2_EE_SPEED is not set.
- Per-frame counters found by comparing memory at 30/60/120: all are "seen this pass" stamps or the oldest-voice choice. None used as time.

| first level | 30 | 60 | 120 |
|---|---|---|---|
| run speed (units/s) | 5.627 | 5.633 | 5.630 |
| jump height | 0.689 | 0.689 | 0.689 |
| ticks/s | 600 | 600 | 600 |
| films, pictures/s | 29.6 | 29.8 | 29.9 |

## Game scripts that step once per frame
The engine clock is not the only timekeeper: the game's own scripts (data on the disc) can run a handler every frame. Two of them move something by a fixed
amount per frame, worked out with the script constant `UPDATES_PER_SEC`, which is 30 on the disc:
- `MGR_CameraAdjust` (camera distance, pitch, height): step = (target - current) / (seconds x `UPDATES_PER_SEC`), added every frame for that many seconds.
- `H_Ben`, "update omni level for this frame": the Omnitrix bar.

With more frames than that the camera overshoots, and the way back starts from the wrong place and overshoots further. `001FE9E8` (end of the loader for script
constants, `001FE958`) now calls a routine in unused space at `002D3720` that sets this one constant, checked by name, to the real rate.

| tree stumps, level 1 | 30 | 60 before | 120 before | 60 now | 120 now |
|---|---|---|---|---|---|
| camera distance on the stump (starts at 7) | 14 | 21 | 35 | 14 | 14 |
| after leaving it | 7.2 | not measured | -77 | 7 | 7 |
| Omnitrix bar used after about 6 s as Big Chill | 2.0 | 4.0 | 8.0 | 2.0 | 2.0 |

A quick search of the scripts loaded in level 1 turned up no other camera or bar stepped this way. A frame counter in the ray blast effect (`FX_RayBlastConstant`) was not followed up, and scripts of later levels were not searched.
A quick save (F5) made before this change still holds the old value. Memory card saves do not.

## Proper widescreen (game-patches/make-widescreen.py)
- 2D camera 00112728: virtual screen 640x480 -> 853x480 (0011280C..). Layout reads its bounds (001128B0), so HUD goes to the real screen edges, fades/bars/backdrops still fill.
- Films 001CDB28/001CD608: raw block uploads, no drawing. Now decoded into depth memory and drawn at 3/4 width on black (routine at 001D9890, list 001D99F0; 001D80F0 and 001E30C0 nopped = unused copy list and its sender).
- Pause grid (Grp_Grid_*, 455 wide) widened to 606.67 only while a full-screen picture (widget flag 8) that has a Grid group itself is open: check 001E2DD8, routine 001D9914, hook 002472A0. The title picture also has flag 8 while Profiles is first laid out, hence the Grid test.
- 3D side culling: planes +30 units outwards = 122/122 frames identical over a run+tips+enemy intro (first level); -30 inwards = all differ. So nothing is cut at the sides.

## Speed (engine-patches/faster.patch)
- The engine's classic renderer takes about 7 of the 8.3 ms per picture in fights. PCSX2's renderer (Direct3D 12) takes about 3 ms, also at 3x resolution. That was the main cause of the dips in fights.
- Stalls of 28 to 63 ms: the memory card file was written and flushed on the emulation thread. A background thread does it now. `PS2_CARD_THREAD=0` brings the old way back.
- `gif.cpp` moved the rest of a buffer forward after every packet, about 21% of the vector unit thread. It keeps an offset now.
- PCSX2's renderer used 3 swap chain buffers. On a 60 Hz desktop, handing over a picture then blocked for 4 to 5.7 ms. With 5 buffers it takes 0.2 ms. `PS2_SWAP_BUFFERS=3` brings the old number back, and `PS2_SWAP_LOG=1` prints the times.

| fights, one PC | before | now |
|---|---|---|
| slowest 1% of frames | 64 to 66 FPS | 115 to 118 FPS |
| longest frame | 20 to 22 ms | 11 to 12.5 ms |

The PC was busier during the final "before" runs, so part of that difference does not come from these changes.

## HD textures and button icons (app/Textures.cs)
- The engine reads PCSX2 texture replacements from the folder in `PS2_TEX_PACK`, subfolders included. The app keeps a pack in `textures\hd` and its own icons in `textures\buttons`, and passes
  one of them, or `textures` for both. The icons are `.dds` files because the engine prefers those to a `.png` of the same name, so they win over the pack's without changing it.
- The game has its button icons in two pictures: the sheet with the icons beside texts (128 x 128, `dcbd03bb1a2b4f9c-88175cd36c1eda8e-00001dd3`) and the controller on the Control Layout
  screen (256 x 256, `2717a17589efbbfb-d4bbc1521a6d263c-00002213`, of which the part from 47 to 208 from the top is shown). The app draws both at four times that size. Alpha 128 is solid.
- Speed with the pack (v0.3) and without it, RTX 4060, Ryzen 9 3900X, 3x, D3D12. Medians of 24 runs each of the first two fights (25 s): 120.0 and 120.0 FPS, slowest 1% of
  frames 112.3 and 110.1 FPS. Medians of 8 runs each from startup through the first fight (145 s): 119.9 and 119.9 FPS, slowest 1% 116.3 and 116.3. Windows reported
  mouse or keyboard input during every one of these runs, so the slowest frames are likely a little worse than on an untouched PC, on both sides.
- The pack's pictures are 6 times the original size. PCSX2's renderer, the one used here, takes any size; the engine's classic one only takes 1, 2, 4 and 8 times.
- The choices are in `options.ini` in the game's folder. `auto` follows `RECOMPLAUNCHER_PAD` from RecompLauncher, otherwise the maker of the first connected controller.
