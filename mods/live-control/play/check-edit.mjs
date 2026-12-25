// Loads an edited save in the bot's game and compares every value with the file. The save goes into a folder of its
// own, so neither the player's saves nor the bot's are touched.
//   node check-edit.mjs make <new folder> <Save.Tools.dll>   edits a copy of the bot's first save, with every kind of edit
//   LC_LIVE_CONFIG=<folder>/live.json pwsh ../start-bot-game.ps1
//   node check-edit.mjs look <folder> <Save.Tools.dll>       loads it, compares, saves in the game, compares again
import fs from "node:fs";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { botGame, call } from "./live.mjs";
import { compareSave, table } from "./compare-save.mjs";

const FILE = "LCSaveFile1";
const GENERAL = "LCGeneralSaveData";
// Every kind of edit there is. Changes and removals go by an item's number in the save.
const EDIT = {
  credits: 5000, quota: 500, filled: 120, days: 2, moon: "Titan", seed: 1234,
  setItems: [{ number: 1, value: 100 }], removeItems: [0],
  addItems: [{ item: "Shotgun", value: 40, detail: 2 }, { item: "Jetpack" }, { item: "Spray paint", detail: 50 }, { item: "Gift", value: 20, detail: "Flask" }],
  buy: ["Teleporter", "Loud horn", "Green suit"],
};
// The bot has bought nothing it could take back, so that is an edit of the edited copy.
const SECOND_EDIT = { takeBack: ["Loud horn"] };

const [mode, target, library] = process.argv.slice(2);
if (!["make", "look"].includes(mode) || !target || !library) {
  throw new Error("node check-edit.mjs make|look <folder> <Save.Tools.dll>");
}
const folder = path.resolve(target);
const saves = path.join(folder, "saves");
const copies = path.join(folder, "copies");

/** Calls one of the save tools; they speak one message a line. */
function saveTool(name, args, from) {
  const message = JSON.stringify({ jsonrpc: "2.0", id: 1, method: "tools/call", params: { name, arguments: args } });
  const run = spawnSync("dotnet", [path.resolve(library)], { input: `${message}\n`, encoding: "utf8", env: { ...process.env, LC_SAVES: from, LC_SAVE_COPIES: copies } });
  if (run.status !== 0) {
    throw new Error(`The save tools ended with ${run.status}: ${run.stderr}`);
  }
  const answer = JSON.parse(run.stdout).result;
  if (answer.isError) {
    throw new Error(`${name}: ${answer.content[0].text}`);
  }
  return JSON.parse(answer.content[0].text);
}

const readSave = () => saveTool("read_save", { save: path.join(saves, FILE), all: true }, saves).values;

function make() {
  if (fs.existsSync(folder)) {
    throw new Error(`${folder} is there already; name a new one`);
  }
  const botSaves = path.join(botGame, "saves");
  const config = JSON.parse(fs.readFileSync(path.join(botGame, "BepInEx/plugins/live-control/live.json"), "utf8"));
  fs.mkdirSync(saves, { recursive: true });
  fs.mkdirSync(copies);
  const first = saveTool("edit_save", { save: path.join(botSaves, FILE), ...EDIT }, botSaves);
  const second = saveTool("edit_save", { save: first.Copy, ...SECOND_EDIT }, botSaves);
  fs.copyFileSync(second.Copy, path.join(saves, FILE));
  fs.copyFileSync(path.join(botSaves, GENERAL), path.join(saves, GENERAL));
  fs.writeFileSync(path.join(folder, "live.json"), JSON.stringify({ ...config, savesFolder: saves }, null, 2));
  console.log([...first.Done, ...second.Done].join("\n"));
}

async function look() {
  // The game that answers has to be the one on this folder's saves.
  const used = (await call("get_value", { path: "ES3Internal.ES3IO.persistentDataPath", depth: 0 })).value;
  if (path.resolve(used) !== saves) {
    throw new Error(`The running game saves to ${used}, not to ${saves}: start it with LC_LIVE_CONFIG=${path.join(folder, "live.json")}`);
  }
  await call("start_session", { file: 1 });
  const loaded = compareSave(readSave(), await call("ship"));
  const picture = path.join(folder, "loaded.jpg");
  fs.writeFileSync(picture, (await call("screenshot")).picture);
  const saved = await call("save_game");
  const kept = compareSave(readSave(), await call("ship"));
  const report = `# The edited save in the running game\n\n## Loaded\n\n${table(loaded)}\n\n## Saved again by the game (${saved.file})\n\n${table(kept)}\n`;
  fs.writeFileSync(path.join(folder, "report.md"), report);
  console.log(report);
  const wrong = [...loaded, ...kept].filter((r) => !r.ok).length;
  console.log(wrong === 0 ? `All the same. Picture: ${picture}` : `${wrong} rows differ. Picture: ${picture}`);
  process.exitCode = wrong === 0 ? 0 : 1;
}

await (mode === "make" ? make() : look());
