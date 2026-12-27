# Route planner

Plans a day's scrap run: which pieces to fetch, in what order, by which entrance, and when to head
back. Two mods use the plan:

| Mod | Does | Needs |
|---|---|---|
| `Route.Guide` | Draws the way on the floor for the player, and says what to do next | Nothing else; only the player sees it |
| `Route.Planner` | Steers the bots of [Lethal Bots](https://thunderstore.io/c/lethal-company/p/TRizzle/LethalBots/), which do the walking, grabbing and fleeing themselves | Lethal Bots |

## The guide
The line starts in front of the player's feet: wide and green to the next stop, thin and yellow to
the scrap after it, thin and blue on the way out and back to the ship. It keeps to the right, so the
way out and the way back lie side by side. A panel names the one thing to do now, what comes after it,
what the quota still lacks, and the time to spare. `K` hides and shows both.

- The errand stands until something happens to it: a piece taken by anyone, a door gone through, a door
  unlocked, the player going 15 m another way, or the day getting too short for it. The way to the next
  stop follows the player four times a second.
- It leads only where a person gets through. The walkable map is made for the monsters, who jump up
  walls and over pits: the guide takes a jump of up to 2.25 m, a rail of up to 2.35 m, a gap no wider
  than a jump at a walk, a drop of up to 15 m, and ladders. A drop of more than 3 m that ends well
  under a roof or a deck is left out, even where a person could step off beside it. The game closes
  most ladders to a player with a two-handed piece, the ship's too; its rear one can be jumped where
  the ground is high.
  In a cluttered room the line can still run under something low, where a person ducks.
- It leads around mines, spikes and turrets where there is a way around, and over the mineshaft's
  elevator where no stairs lead. It takes no account of monsters.
- Tools in the first four slots leave fewer hands for scrap. The slots that reserved-slot mods add are
  not counted: they come after the game's own and hold tools.
- Scrap the player takes along from the ship, a shotgun or a stop sign to hit with, counts as a tool until it
  leaves the hands.
- A two-handed piece is the last of its load, as the game lets nobody take anything more with it in hand.
- Aboard is the ship's room. Scrap on the deck outside it is gone when the ship leaves, so it counts for nothing.
- With scrap in hand outside, it leads to the ship. The Apparatus is left out unless a setting says so.
- The walkable map is there on every player's machine from the moment the ship lands: each game builds
  its own when the facility is made (`RoundManager.FinishGeneratingLevel`).

Settings are in `BepInEx/config/route.guide.cfg`: the hour to be back, the player's pace, the key.

## How the plan is made
- It knows every piece of scrap in the facility: place, value, weight, and whether it takes both
  hands.
- Distances are walking distances over the walkable map. A piece no way leads to, such as
  one behind a locked door, is left out.
- It searches many orders and trips ahead for the most value aboard by the time the bots are due
  back (`Return to ship time` in Lethal Bots' settings). No piece is taken that can't be brought
  back by then.
- The bots' plan is made again every few seconds and whenever something changes. Several bots don't
  plan for the same pieces.

For the bots it takes no account of monsters: a bot that meets one flees by its own rules, and the plan goes on
from wherever it ends up. Nor of turrets: the bots walk around mines by themselves but not around
turrets, so fetching a piece past a turret can kill the bot.

## Parts
| Part | What it does |
|---|---|
| `Route.Planner/Thinking/` | The planning itself. It doesn't touch the game, so the tests run without it. |
| `Route.Planner/Distances.cs`, `Advisor.cs` | Read the facility and the bot, and keep each bot's plan. |
| `Route.Planner/BotPatches.cs` | Hand the plan to the bot: its next piece, when to go home, which entrance. |
| `Route.Guide/Thinking/` | The player's way, the shape of the line and the panel's words. Not touching the game either. |
| `Route.Guide/Eyes.cs`, `Ground.cs` | Read the player, the scrap, the facility and its walkable map. |
| `Route.Guide/GuideScreen.cs`, `FloorLines.cs` | Follow the player, and draw the line and the panel. |

## Use
The bots' settings are in `BepInEx/config/route.planner.cfg`, with a switch that leaves the bots to
themselves for comparison. Each change of plan is a line in `BepInEx/LogOutput.log`.

Tests. The guide's run on four facilities live control wrote down in the running game, with their rooms, scrap
and traps where they were; one follows the line through a whole day:

```bash
dotnet test --project tests/Route.Tests
```

Build both and put them into the bot's game, which loads them at its next start:

```bash
pwsh publish.ps1
```

The guide alone, into the player's own r2modman profile:

```bash
pwsh publish.ps1 -Player
```
