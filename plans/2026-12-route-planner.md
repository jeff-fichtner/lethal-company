# Route planner

**Status:** building
**Started:** 2026-12-11

## Goal
A route planner that guides Jeff through the facility: which scrap to grab, in what order, and
when to head back, drawn as a line on the floor to follow. Jeff follows the route himself; the
planner's behavior is ours to own and tune.

## Score
A run is scored by how many moons it gets through before a quota is missed. There is no
real-time clock. Each in-game day still ends when the ship leaves at midnight, so the planner
aims for the biggest haul per day, not the quickest exit.

## Approach
Start from existing mods wherever one does the job. Ours is the planner: which scrap, in what
order, and when to head back.

| Piece | Comes from |
|---|---|
| Line to the exits | LeadMeOut, as it is |
| Bot that walks, grabs, flees and returns to the ship | Lethal Bots, with our planner choosing its next item |
| Same maze again, skipped waits | Imperium, as it is |
| A bot's view on the ship's screen | OpenBodyCams, as it is |
| Reading the game, measuring hauls | Our [live control](../mods/live-control/) |
| The planner, and the line for its route | Ours |

## Steps
1. **Trial (passed 2026-12-16):** LeadMeOut, Lethal Bots and Imperium run together in the bot's
   game, and a bot brings scrap back to the ship.
2. **Camera (passed 2026-12-16):** the ship's normal switch button cycles to a bot, and the screen shows its view.
3. **Best loop (built 2026-12-16):** the planner picks the scrap and the order to collect it, then the way back.
   The bot follows it.
4. **Tuning:** replay the same maze from its seed, change the planner, and compare the haul with
   Lethal Bots' own choice, which is the nearest scrap it can see. Then the same on other seeds.
   First comparison done 2026-12-16, below.
5. **Route for Jeff (built 2026-12-25, followed for whole days in the bot's game 2026-12-26):** the planner's route drawn on the floor to
   follow, with a panel that says what to do next. How it works: [route-planner](../mods/route-planner/README.md).

## Inputs → Outputs
The maze layout, exits, scrap positions and values, the time of day → a route drawn in the
world.

## Constraints
- Game: Steam build 22825947 (2026-04-29), Unity 2022.3.62f2, Mono.
- Loaded by BepInEx through r2modman.
- Must work alongside the reserved-slot mods in the `Default` profile, which change how much
  Jeff can carry.
- The paths are readable as soon as the ship lands, in every player's game and not only the host's: each
  builds its own walkable map when the facility is made (read in the game's code).
- Known trouble in Lethal Bots: at the Company a bot can't find its way back to the ship, and a
  beehive beside the path can hold a bot in the ship's doorway for hours.
- LeadMeOut and Lethal Bots ask for everyone in the lobby to have them installed.
- Lethal Bots is MIT and Apache 2.0: its code can be changed and shared with its license file.
  Imperium is GPL 3.0 and LeadMeOut's repository states no license: use both, copy from neither.

## Mods used
- [live-control](../mods/live-control/) (ours)
- [route-planner](../mods/route-planner/) (ours)
- [LeadMeOut](https://thunderstore.io/c/lethal-company/p/Yakka_Productions/LeadMeOut/) 2.0.1
- [Lethal Bots](https://thunderstore.io/c/lethal-company/p/TRizzle/LethalBots/) 13.1.1
- [Imperium](https://thunderstore.io/c/lethal-company/p/giosuel/Imperium/) 1.4.0
- [OpenBodyCams](https://thunderstore.io/c/lethal-company/p/Zaggy1024/OpenBodyCams/) 3.0.13, with
  its ship upgrade turned off (otherwise the camera waits for an antenna from the store)

Two dependencies need newer versions than the mods list: NavMeshLib 3.2.4 (with 3.0.0 the bots
stand still) and FixPluginTypesSerialization 1.1.4 (with 1.1.1 the bots' settings don't load).

## Comparison, 2026-12-16
41 Experimentation, clear weather, day 1, one bot, a fresh game for each run, one run per cell.
Bots due back at 18:36. The Apparatus (80 on each map) was off limits and is not in the totals.

| Seed | On the map | Planner | Lethal Bots alone |
|---|---|---|---|
| 73310272 | 191 | 175 | 121 |
| 1001 | 255 | 148 | 66 |
| 2002 | 198 | 147 | 0 |
| 3003 | 301 | 263 | 205 |
| 4004 | 282 | 154 | 83 |
| **Total** | **1227** | **887 (72%)** | **475 (39%)** |

- The 0 is a fault in Lethal Bots: a bot whose slots are full of keys stands at the entrance all
  day. Without that seed it is 740 against 475.
- No bot died. With one run each, how much the result varies from run to run is unknown.
- The planner's bot stops when no further round trip fits before it is due back, between about
  15:00 and 17:30 in these runs.
- The same seed gives the same maze and scrap in every fresh game.
- Not tried: other moons and weather in a comparison, several bots at once, the Apparatus allowed,
  a later return time.
- The planner takes no account of monsters.

## The fair player's counted game, 2026-12-27
A player that knows only what it has seen, scanned or heard, alone, from a new save until the crew was fired. One
game on one commit (`7665523`), 46 minutes, no save loaded, nobody at the keys.

| Day | Where | What happened | Aboard after it |
|---|---|---|---|
| 1 | Assurance | One piece (13) in six hours; stood still once and got on | 13 |
| 2 | Assurance | Two rounds: soccer ball 70, laser pointer 78, large axle 38 | 199 |
| 3 | Company, at 77% | Sold all of it for 152: **first quota met** (130), a day early | 0 |
| 4 | Assurance | Two rounds: the Apparatus 80, magnifying glass 55, bottles 45 | 180 |
| 5 | Assurance | One piece: bottles 46 | 226 |
| 6 | Assurance | Cookie pan (30) dropped when a snare flea took hold; out with 11 health, and stayed aboard | 226 |
| 7 | Company, at 100% | Sold all of it for 226 of 237: **fired, 11 short** | 0 |

- It lived through all five days on a moon. The second quota was lost with the cookie pan: it would have made 256.
- A better player goes back in for the pan, or shakes the flea off by leaving at once: this one explored on for a quarter of
  an hour of the game's clock with it on the head. On day 1 and day 5 such a player finds more than one piece; 13 and 46 were what it saw.
- The building it saw little of is what holds it back: the days end with openings left, not with nothing to carry.
- Practice before it, each season from a new save: 6 of 11 met the first quota (one of them with a hand at the counter), none the second.

## Notes & screenshots
