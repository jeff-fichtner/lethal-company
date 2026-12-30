// A fair game, day after day until the crew is fired: picks a moon by the weather on the terminal, buys what is missing, works the day, sells
// at the Company once what is aboard meets the quota, saves each night. Everything goes into one folder.
// node fair-season.mjs <folder> <save file 1-3> counted|practice [most days]        stops between two days when <folder>/stop exists
// Started again on the same folder, it goes on from the save the game was opened on, and writes that down.
// A counted game begins on a save that wasn't there, right after start_session, and runs on one commit from start to end.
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
process.on("uncaughtException", (error) => {
  tell(`!! ${new Date().toISOString()} the script stopped: ${error.message}`);
  process.exit(1);
});
const log = path.join(folder, "log.txt");
const before = fs.existsSync(log) ? fs.readFileSync(log, "utf8") : "";
if (/^FIRED$/m.test(before)) {
  throw new Error("This game is over: the crew was fired. Another one gets a folder of its own");
}
const mod = await health();
if (kind === "counted") {
  const head = execFileSync("git", ["rev-parse", "HEAD"], { cwd: import.meta.dirname, encoding: "utf8" }).trim();
  const changed = execFileSync("git", ["status", "--porcelain", "--", ".."], { cwd: import.meta.dirname, encoding: "utf8" }).trim();
  if (mod.commit !== head || changed !== "") {
    throw new Error(`A counted game runs on one commit: the mod is ${mod.commit}, the scripts ${head}${changed && " with changes"}`);
  }
  const name = path.basename(folder);
  if (!mod.counted) {
    await call("count_game", { run: name });
  } else if (mod.counted.run !== name || mod.counted.fired) {
    throw new Error(`The game counts ${mod.counted.run}${mod.counted.fired ? ", which is over" : ""}, not ${name}`);
  }
}
const type = async (commands) => (await call("fair_ship", { act: "type", commands })).screens.map((s) => s.screen);

/** Sells at the Company. Tells whether the crew was fired after it. */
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
  const { fired } = await until("orbit", 240, path.join(folder, `day-${day}-company`));
  await pause(12);
  return fired;
}

const start = await run();
if (start.phase !== "orbit") {
  throw new Error(`A season goes on in orbit only, and the ship is ${start.phase}`);
}
const first = start.daysPlayed + 1;
const again = new RegExp(`^-- day ${first}: `, "m").test(before);
tell(`== ${new Date().toISOString()} ${kind} game on ${mod.commit.slice(0, 7)}, ${before ? "gone on with" : "begun"} at day ${first}${again ? ", WHICH IS PLAYED AGAIN: a stop cut it short, and the save before it was opened" : ""}`);

for (const cut of [`day-${first}`, `day-${first}-company`].map((name) => path.join(folder, name)).filter(fs.existsSync)) {
  // The pictures of a day cut short stay, beside those of the day played instead.
  fs.renameSync(cut, `${cut}-cut-${Date.now()}`);
}

for (let day = first; day < first + Number(most) && !fs.existsSync(path.join(folder, "stop")); day++) {
  const now = await run();
  const stop = nextStop(now);
  let fired;
  if (stop.sell) {
    tell(`-- day ${day}: ${stop.why}`);
    fired = await sell(day, stop.sell);
  } else {
    const { moon, weather } = moonsOn((await type("moons"))[0]);
    const list = shopping(now);
    if (list.length > 0) {
      await type(list.map((what) => `${what} 1; confirm`).join("; "));
    }
    tell(`-- day ${day}: ${moon} (${weather}), ${now.daysLeft} days left, bought ${list.join(" and ") || "nothing"}`);
    const end = await playDay({ moon, folder: path.join(folder, `day-${day}`), fetch: list.length > 0, enough: enoughToday(now), tell });
    fired = end.fired;
    tell(`   ${end.alive ? "alive" : "died"} on ${end.moon}, aboard ${end.startedWith} -> ${end.ship.value}`);
  }
  if (kind === "counted") {
    for (const record of ["counted-game.json", "counted-calls.txt"]) {
      fs.copyFileSync(path.join(botGame, "saves", record), path.join(folder, record));
    }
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
