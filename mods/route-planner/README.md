# Route planner

Plans a day's scrap run: which pieces to fetch, in what order, by which entrance, and when to head
back. It steers the bots of [Lethal Bots](https://thunderstore.io/c/lethal-company/p/TRizzle/LethalBots/),
which do the walking, grabbing and fleeing themselves.

## How it decides
- It knows every piece of scrap in the facility: place, value, weight, and whether it takes both
  hands.
- Distances are walking distances over the map the bots walk on. A piece no way leads to, such as
  one behind a locked door, is left out.
- It searches many orders and trips ahead for the most value aboard by the time the bots are due
  back (`Return to ship time` in Lethal Bots' settings). No piece is taken that can't be brought
  back by then.
- The plan is made again every few seconds and whenever something changes. Several bots don't plan
  for the same pieces.

It takes no account of monsters: a bot that meets one flees by its own rules, and the plan goes on
from wherever it ends up. Nor of turrets: the bots walk around mines by themselves but not around
turrets, so fetching a piece past a turret can kill the bot.

## Parts
| Part | What it does |
|---|---|
| `Thinking/` | The planning itself. It doesn't touch the game, so the tests run without it. |
| `Distances.cs`, `Advisor.cs` | Read the facility and the bot, and keep each bot's plan. |
| `BotPatches.cs` | Hand the plan to the bot: its next piece, when to go home, which entrance. |

## Use
Settings are in `BepInEx/config/route.planner.cfg`, with a switch that leaves the bots to
themselves for comparison. Each change of plan is a line in `BepInEx/LogOutput.log`.

Tests:

```bash
dotnet test --project tests/Route.Tests
```

Build and put into the bot's game, which loads it at its next start:

```bash
pwsh publish.ps1
```
