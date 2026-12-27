# Live control

A mod for the bot's own game that lets Claude read, change and play it while it runs: the MCP server
`lethal-ai`, on this machine only, behind a token. The bot's game has mods and saves of its own, so the
player's stay as they are.

| Tools | Do |
|---|---|
| `start_session`, `save_game` | Host a game without Steam on one of the bot's saves; save the run as the game does, which is in orbit only |
| `practice_missed` | After a fair practice day: each piece left in the building, whether the player knew it, and where the way to it leaves the ground it saw. `play/fair-practice.mjs` plays such days in a row, one line each |
| `fair_ship`, `fair_day`, `fair_sell`, `fair_run`, `fair_known` | A player of its own (`src/Live.Tools/Fair`) that knows only what it has seen, scanned or heard: work the ship, work a day, sell, and tell how it goes |
| `count_game` | Makes a new game a counted one (below) |
| `game_state`, `surroundings`, `ship`, `where` | Read the run, the moon, the ship as a save would hold it, the room |
| `events` | What happened since the last call, or as soon as something happens: landings, hours, items, health, deaths, monsters, scrap aboard, credits, quota |
| `walk_to`, `go_through`, `grab`, `drop_all`, `hold_item`, `use_item`, `use`, `press`, `look_at`, `stop`, `terminal` | Play with the game's own keys, so its rules hold as for a person |
| `get_value`, `set_value`, `call_function`, `find_members` | Reach anything in the game by name |
| `screenshot`, `triggers`, `way`, `person_way`, `links`, `feel_around` | See, and find the way: the monsters' (`way`), and the one a person can take (`person_way`) |
| `record`, `recorded` | Write down the ways a person walks |
| `reload_tools` | Take a new build of the tools into the running game |

`events` with `wait` keeps the call open for up to five minutes and answers the moment something happens. It
looks four times a second, keeps the last 500, and says when some were missed.

## Nothing goes out
The bot's game sends nothing to Steam, Discord or anyone else: no achievements, statistics, scores, lobbies or
activity.

- It plays a copy of the installed game, without the libraries that reach Steam and Discord, without Unity's crash
  reporter, and without NVIDIA's DLSS, which asks NVIDIA for new settings (`closed-game.ps1`). The player's own game is only read.
- In the copy the game's maker has another name, so Unity keeps the bot's window settings, log and folder apart from the
  player's. The same name goes into the bot's copy of any mod that spells out the player's folder.
- The mod refuses every web request to another machine. It closes the game when it can't, or when the game isn't the copy.
- The start refuses when a library is found anyway, when a file of the game isn't the one that was read
  (`read-game.txt`), when a mod names a way to the web and that very file hasn't been read, or when live control isn't
  the present build. `pwsh start-bot-game.ps1 -Check` looks at all this and starts nothing.
- `watch-bot-game.ps1` runs beside the game. It closes the game on any connection beyond this machine and when it can't
  look; the game also ends when the watch does. It looks every few seconds, so it is the second line: what keeps the
  game in is the copy and the mod. It writes to `watch.log` in the bot's folder.

## Beside a person at the same machine
- The window stays below all others and never takes the keyboard: the mod turns down every try of the game to come to
  the front, and the game is silent. With `start-bot-game.ps1 -Show` a person plays it, and none of this holds.
- The player's own games go first. The start refuses, and the watch closes the bot's game, while one is open: any program
  with a window that runs from a Steam folder, or that hides where it runs from.
- The game takes up to 5 GB of memory. The start wants 4 GB left beside it; the watch closes it below 3 GB, and when it
  keeps the keyboard.

After an update of the game: read what it sends out, as `closed-game.ps1` says, then write its files down as read:

```bash
pwsh -Command '. ../../read-env.ps1; ./closed-game.ps1 -Install (Get-Setting LC_INSTALL) -Bot (Get-Setting LC_BOT_GAME) -Accept'
```

## A counted game
A fair game from a new save until the crew is fired:

```bash
pwsh start-bot-game.ps1
node play/cli.mjs start_session '{"file":1}'
node play/fair-season.mjs ../../out/runs/fired-1 1 counted
```

The script calls `count_game`, which takes only a save that wasn't there before, a build from a commit, and a game in which no
tool was called that gives more than a player has. From then on such tools are refused, `reload_tools` too. This stands in
`counted-game.json` beside the saves, so a restart keeps it: the run's name, the commit, the mods, the one save, each time that
was opened again and what it held, and when the crew was fired. After that nothing plays on. Every call that does something
stands in `counted-calls.txt`. To play without the lock again, take both files away with the game closed.

A stop between two days: a file named `stop` in the run's folder. To go on, start the game and the session again and call
the same script: it goes on from the last save in orbit and writes that down.

## Parts
| Part | What it does |
|---|---|
| `src/Live.Host` | Stays loaded: the server, the game's thread, the bot's save folder, and what refuses web requests |
| `src/Live.Tools` | The tools, replaced while the game runs |
| `src/Live.Tools/Thinking` | What decides without touching the game, so the tests run without it |
| `src/Live.Protocol` | MCP, and reaching objects by path |
| `*.ps1` | Publish, start the closed copy, and watch it |
| `play/` | Scripts that play: a day, a season, checking an edited save |

## Use
Settings are in the repo's `.env` (see `.env.example`). Build, and start the bot's game:

```bash
pwsh publish.ps1
pwsh start-bot-game.ps1
node play/cli.mjs start_session '{"file":1}'
node play/cli.mjs events '{"wait":60}'
```

An edited save, in a folder of its own. `make` needs no game; `look` compares every value with the running game,
lets the game save, and compares again:

```bash
node play/check-edit.mjs make ../../out/runs/edited-save ../../out/save-tools/Save.Tools.dll
LC_LIVE_CONFIG="$(realpath ../../out/runs/edited-save/live.json)" pwsh start-bot-game.ps1
node play/check-edit.mjs look ../../out/runs/edited-save ../../out/save-tools/Save.Tools.dll
```

A day that does only what the route guide says, with a picture at every stop (the guide has to be in the bot's game):

```bash
node play/follow-guide.mjs experimentation ../../out/runs/guide-day
```

Tests:

```bash
dotnet test --project tests/Live.Tests
node --test play/compare-save.test.mjs play/guide-view.test.mjs
pwsh tests/watch/try-watch.ps1
```
