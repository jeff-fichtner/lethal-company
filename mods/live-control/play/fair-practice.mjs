// Practice days for the fair player, one after the other, each on a seed of its own, and one line about each: what it brought home, and what ended it.
// Practice only: it sets the seed and holds the deadline back. node fair-practice.mjs <folder> <days> <moons, by commas, or choose> [seeds, by commas] [speed] [what a day has to bring]
import fs from "node:fs";
import path from "node:path";
import { call } from "./live.mjs";
import { pause, read } from "./ship.mjs";
import { moonsOn } from "./fair-choices.mjs";
import { playDay, run } from "./fair-day.mjs";

const [target, days, moons, seeds = "", speed = "1", enough = "90"] = process.argv.slice(2);
if (!target || !days || !moons) {
  throw new Error("Where to, how many days, and which moons? node fair-practice.mjs ../../out/runs/practice/p1 6 experimentation,assurance");
}
const folder = path.resolve(target);
fs.mkdirSync(folder, { recursive: true });
const set = (path, value) => call("set_value", { path, value });
const table = (line) => {
  fs.appendFileSync(path.join(folder, "table.txt"), `${line}\n`);
  console.log(line);
};
const moonList = moons.split(",");
const seedList = seeds.split(",").filter(Boolean).map(Number);

for (let day = 1; day <= Number(days) && !fs.existsSync(path.join(folder, "stop")); day++) {
  // "choose" picks by the weather on the terminal, as in a season.
  const moon = moons === "choose"
    ? moonsOn((await call("fair_ship", { act: "type", commands: "moons" })).screens[0].screen, "").moon
    : moonList[(day - 1) % moonList.length];
  const seed = seedList[day - 1] ?? 1 + Math.floor(Math.random() * 99_999_998);
  const name = `${path.basename(folder)}-${day}`;
  await set("StartOfRound.Instance.overrideRandomSeed", true);
  await set("StartOfRound.Instance.overrideSeedNumber", seed);
  await set("TimeOfDay.Instance.timeUntilDeadline", 3 * (await read("TimeOfDay.Instance.totalTime")));
  // Weeds spread with every day on a moon, and Bush Wolves live in them: after weeks of practice there are more than a season ever sees.
  for (let level = 0; level < (await read("StartOfRound.Instance.levels.Length")); level++) {
    await set(`StartOfRound.Instance.levels[${level}].moldSpreadIterations`, 0);
  }
  await set("UnityEngine.Time.timeScale", Number(speed));
  const before = await run();
  const fetch = !before.tools.some((t) => /flashlight/i.test(t));
  if (fetch) {
    await set("HUDManager.Instance.terminalScript.groupCredits", 60);
    await call("fair_ship", { act: "type", commands: "pro flashlight 1; confirm" });
  }
  const log = [];
  let missed = null;
  const end = await playDay({
    moon,
    fetch,
    enough: Number(enough),
    stranded: () => call("call_function", { path: "StartOfRound.Instance.ShipLeave" }),
    folder: path.join(folder, name),
    tell: (line) => {
      log.push(line);
      fs.writeFileSync(path.join(folder, `${name}.log`), `seed ${seed}\n${log.join("\n")}\n`);
    },
    over: async () => {
      missed = await call("practice_missed").catch((error) => ({ error: error.message }));
      fs.writeFileSync(path.join(folder, `${name}.missed.json`), JSON.stringify(missed, null, 1));
    },
  });
  await set("UnityEngine.Time.timeScale", 1);
  const last = log.filter((l) => /aboard at|hurt|died/.test(l)).slice(-3).map((l) => l.trim().slice(0, 90));
  table(`${name} ${end.moon} seed ${seed}: ${end.alive ? "home" : "DIED"}, brought ${end.ship.value - end.startedWith}, left ${missed?.left} in ${missed?.count}, health ${end.healthThen}; ${last.join(" | ")}`);
  await pause(3);
}
