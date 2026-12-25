# Live control

A mod for the bot's own game that lets Claude read, change and play it while it runs: the MCP server
`lethal-ai`, on this machine only, behind a token. The bot's game has mods and saves of its own, so the
player's stay as they are.

| Tools | Do |
|---|---|
| `start_session`, `save_game` | Host a game without Steam on one of the bot's saves; save the run as the game does, which is in orbit only |
| `game_state`, `surroundings`, `ship`, `where` | Read the run, the moon, the ship as a save would hold it, the room |
| `events` | What happened since the last call, or as soon as something happens: landings, hours, items, health, deaths, monsters, scrap aboard, credits, quota |
| `walk_to`, `go_through`, `grab`, `drop_all`, `hold_item`, `use_item`, `use`, `press`, `look_at`, `stop`, `terminal` | Play with the game's own keys, so its rules hold as for a person |
| `get_value`, `set_value`, `call_function`, `find_members` | Reach anything in the game by name |
| `screenshot`, `triggers`, `way`, `feel_around` | See, and find the way |
| `record`, `recorded` | Write down the ways a person walks |
| `reload_tools` | Take a new build of the tools into the running game |

`events` with `wait` keeps the call open for up to five minutes and answers the moment something happens. It
looks four times a second, keeps the last 500, and says when some were missed.

## Parts
| Part | What it does |
|---|---|
| `src/Live.Host` | Stays loaded: the server, the game's thread, the bot's save folder |
| `src/Live.Tools` | The tools, replaced while the game runs |
| `src/Live.Tools/Thinking` | What decides without touching the game, so the tests run without it |
| `src/Live.Protocol` | MCP, and reaching objects by path |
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

Tests:

```bash
dotnet test --project tests/Live.Tests
node --test play/compare-save.test.mjs
```
