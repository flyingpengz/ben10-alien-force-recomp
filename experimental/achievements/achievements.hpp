#pragma once
// Recomp Achievements (third_party/rl-achievements): reports the game's progress to RecompLauncher, or to a log with RL_ACH_TEST.
namespace ps2::host {
void achievements_start();   // before the first frame and before a state is loaded
void achievements_stop();
}
