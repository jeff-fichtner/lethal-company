// A fair game, day after day until the crew is fired: picks a moon by the weather on the terminal, buys what is missing, works the day, sells
// at the Company once what is aboard meets the quota, saves each night. Everything goes into one folder.
// node fair-season.mjs <folder> <save file 1-3> counted|practice [most days]        stops between two days when <folder>/stop exists
// Started again on the same folder, it goes on from the save the game was opened on, and writes that down.
// A counted game needs count_game called on the new save before, and runs on one commit from start to end.
import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { botGame, call, health } from "./live.mjs";
import { pause } from "./ship.mjs";
import { picture, playDay, run, until } from "./fair-day.mjs";
import { enoughToday, moonsOn, nextStop, shopping } from "./fair-choices.mjs";

const [target, file, kind, most = "999"] = process.argv.slice(2);
if (!target || !file || !["counted", "practice"].includes(kind)) {
  throw new Error("Where to, which save, and does it count? node fair-season.mjs ../../out/runs/practice/s1 3 practice");
}
const folder = path.resolve(target);
fs.mkdirSync(path.join(folder, "saves"), { recursive: true });
const tell = (line) => {
  fs.appendFileSync(path.join(folder, "log.txt"), `${line}\n`);
  console.log(line);
};
const git = (...args) => execFileSync("git", args, { cwd: import.meta.dirname, encoding: "utf8" }).trim();
const commit = git("rev-parse", "HEAD");
if (kind === "counted") {
  if (!(await health()).counted) {
    throw new Error("The game isn't counted: call count_game on the new save first");
  }
  if (git("status", "--porcelain", "--", "..") !== "") {
    throw new Error("A counted game runs on committed code only");
  }
}
const about = path.join(folder, "season.json");
const known = fs.existsSync(about) ? JSON.parse(fs.readFileSync(about, "utf8")) : null;
if (kind === "counted" && known && known.commit !== commit) {
  throw new Error(`This game was begun on ${known.commit}, and this is ${commit}`);
}
if (!known) {
  fs.writeFileSync(about, JSON.stringify({ kind, commit, begun: new Date().toISOString() }, null, 1));
}
const type = async (commands) => (await call("fair_ship", { act: "type", commands })).screens.map((s) => s.screen);

async function sell(day, wanted) {
  await call("fair_ship", { act: "fly", moon: "company" });
  await call("fair_ship", { act: "land" });
  await until("landed", 120);
  await pause(4);
  await call("fair_sell", { wanted });
  let line = 0;
  for (let shot = 0; ; shot++) {
    const now = await run(line);
    now.told.forEach((t) => tell(`  ${t}`));
    line = now.lines;
    if (!now.busy) {
      break;
    }
    if (shot === 12) {
      await picture(path.join(folder, `day-${day}-company`), "desk");
    }
    await pause(3);
  }
  await picture(path.join(folder, `day-${day}-company`), "sold");
  if ((await run()).alive) {
    await call("fair_ship", { act: "take_off" });
  }
  await until("orbit", 240);
}

/** Lets the ship's screens run out after a day. Tells whether the crew was fired, with pictures of it. */
async function endOfDay() {
  let fired = false;
  for (let second = 0; second < 15 || (await run()).fired; second++) {
    if ((await run()).fired) {
      fired = true;
      await picture(path.join(folder, "fired"), String(second).padStart(2, "0"));
    }
    await pause(1);
  }
  return fired;
}

const start = await run();
const first = start.daysPlayed + 1;
tell(`== ${new Date().toISOString()} ${kind} game on ${commit.slice(0, 7)}, ${known ? "gone on with after a stop, from the last save in orbit," : "begun"} at day ${first}`);

const cut = path.join(folder, `day-${first}`);
if (fs.existsSync(cut)) {
  // The day the stop cut short: its pictures stay, beside those of the day played instead.
  fs.renameSync(cut, `${cut}-cut-${Date.now()}`);
}

for (let day = first; day < first + Number(most) && !fs.existsSync(path.join(folder, "stop")); day++) {
  const before = await run();
  const stop = nextStop(before);
  if (stop.sell) {
    tell(`-- ${stop.why}`);
    await sell(day, stop.sell);
  } else {
    const { moon, weather } = moonsOn((await type("moons"))[0], before.moon);
    const list = shopping(before);
    if (list.length > 0) {
      await type(list.map((what) => `${what} 1; confirm`).join("; "));
    }
    tell(`-- day ${before.daysPlayed + 1}: ${moon} (${weather}), ${before.daysLeft} days left, bought ${list.join(" and ") || "nothing"}`);
    const end = await playDay({ moon, folder: path.join(folder, `day-${day}`), fetch: list.length > 0, enough: enoughToday(before), tell });
    tell(`   ${end.alive ? "alive" : "died"} on ${end.moon}, aboard ${end.startedWith} -> ${end.ship.value}`);
  }
  const fired = await endOfDay();
  if (kind === "counted") {
    fs.copyFileSync(path.join(botGame, "saves", "counted-game.json"), path.join(folder, "counted-game.json"));
  }
  if (fired) {
    tell("FIRED");
    break;
  }
  const after = await run();
  tell(`   quota ${after.quotasDone + 1} of ${after.quota}, ${after.daysLeft} days left, ship ${after.ship.count} worth ${after.ship.value}, credits ${after.credits}`);
  const saved = await call("save_game");
  fs.copyFileSync(path.join(botGame, "saves", `LCSaveFile${file}`), path.join(folder, "saves", `after-${day}`));
  tell(`   saved: ${JSON.stringify(saved).slice(0, 120)}`);
}
