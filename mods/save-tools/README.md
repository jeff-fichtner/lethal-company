# Save tools

The MCP server `lethal-saves`. It reads the game's save files in full and writes
changed copies, with the game closed. A save is only ever read. A copy goes into a new folder, under the name the game looks for.

| Tool | Does |
|---|---|
| `list_saves` | Every save in the save folders, and every edited copy |
| `read_save` | What a save holds; with `all`, every key as the file has it |
| `names` | The items, furniture, upgrades, suits and moons an edit can name |
| `edit_save` | Writes a changed copy, and answers with old and new values |

## What can be edited

Each was checked against how the game (version 81) loads it.

| Argument | Sets | Good to know |
|---|---|---|
| `credits` | The crew's credits, up to 10,000,000 | The game cuts more than that at the next purchase. It adds a saved refund to them on load, so that is set to 0 |
| `quota`, `filled` | The profit quota, and how much of it is filled | Up to 1,000,000,000, the game's own limit for a quota |
| `days` | Whole days left, 0 to 3 | Written as the time the game itself has left with that many days to go |
| `moon` | The moon the ship is at | |
| `seed` | The weather and the shop's sales until the next landing | Landing draws a new seed, so it never chooses the maze |
| `setItems`, `removeItems`, `addItems` | The items in the ship: kind, value, place, shells, how full a can is, what a gift holds | 400 at most: the game saves no more. A value is 1,000,000 at most, so that the game's sums fit |
| `buy`, `takeBack` | Furniture, upgrades and suits | A new piece stands where the shop delivers it |

## What can't, and why

- **The maze of the next landing:** the game draws a new seed as it lands.
- **More than 3 days:** the Company's price falls with each day left, and from 5 days on is below nothing.
- **44 Liquidation:** it is in the game's list, but there is no scene to land in.
- **What comes with the ship** (cupboard, bunkbeds, terminal and so on): it is there whatever the save says.
- **A radar booster's name, and the item `box`:** the game picks the name, and has nothing to load for the box.
- **Items next to a mod's items:** the save has values only for scrap, in a list of their own. With a kind the game's own
  list doesn't have, which value belongs to which item can't be told. Other edits still work.
- **The general file** (settings, level, the slot in use) and the weekly challenge: read only.

## The format

16 random bytes, then JSON under AES-128-CBC. The key is PBKDF2-SHA1 of the game's password with those 16 bytes as salt, 100
rounds. Each key has a type and a value. This is how [Easy Save 3](https://docs.moodkie.com/product/easy-save-3/), the
library the game uses, packs a file; [es3-editor](https://github.com/alextusinean/es3-editor) is an open
editor for it. No code is taken from either.

`GameLists.cs` holds the names behind the numbers, from version 81. When the general file beside a save says another
version last played it, edits that use those numbers are refused, on its copies too. After an update, read the
lists again with live control: `StartOfRound.Instance.allItemsList.itemsList`, `.unlockablesList.unlockables` and `.levels`.

## In the game

[`live-control/play/check-edit.mjs`](../live-control/play/check-edit.mjs) makes a copy with every kind of edit, loads it in the
bot's game from a folder of its own, and compares each value before and after the game saves it again.

## Settings

Both are required, and are read from the environment.

| Name | What |
|---|---|
| `LC_SAVES` | The folders to read saves from, separated by `;` |
| `LC_SAVE_COPIES` | The folder for copies. It has to exist, and can't be in a folder with saves |

## Registering it in Claude

From the repo's folder, in PowerShell. For a newer build, the first two lines are
enough, once the sessions that use the server are closed: they keep its files open.

```powershell
New-Item -ItemType Directory -Force out\edited | Out-Null
dotnet publish mods\save-tools\src\Save.Tools -c Release -o out\save-tools
claude mcp add lethal-saves --scope user -e "LC_SAVES=$env:USERPROFILE/AppData/LocalLow/ZeekerssRBLX/Lethal Company;$PWD/out/bot-game/saves" -e "LC_SAVE_COPIES=$PWD/out/edited" -- dotnet "$PWD/out/save-tools/Save.Tools.dll"
```

## Checks

`check.ps1` takes the settings from the repo's `.env` and runs both sets of tests: on made-up saves, and on every save in
`LC_SAVES`, which it only reads.

```powershell
powershell -ExecutionPolicy Bypass -File mods\save-tools\check.ps1
```
