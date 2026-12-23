# Lethal Company

The folder layout is in [README.md](README.md). The direction is in
[plans/2026-12-route-planner.md](plans/2026-12-route-planner.md): a route planner that guides
Jeff through the facility. Ask before widening it.

## Where the game lives on this machine
- Install: `C:\Program Files (x86)\Steam\steamapps\common\Lethal Company` (Steam). It is a
  Unity game; its data is in `Lethal Company_Data\`.
- Saves and the game's log (`Player.log`): `%USERPROFILE%\AppData\LocalLow\ZeekerssRBLX\Lethal Company\`.
- Mods: managed by r2modman, one profile named `Default`, in
  `%APPDATA%\r2modmanPlus-local\LethalCompany\profiles\Default\` (plugins under `BepInEx\plugins\`).

These paths differ per machine. Code takes them from configuration and fails loudly when
one is missing or wrong; it never guesses a default.
