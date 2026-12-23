// Plays day after day until the crew is fired: a moon with fair weather each day, the Company on the day of the
// deadline. Stops between two days when <file>.stop exists. One line per day goes to the file given, the days themselves to a file each beside it. node season.mjs <file>
import fs from "node:fs";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { call } from "./live.mjs";

// Best first. Adamance is left out: its tulip snakes carry the bot off and drop it.
const MOONS = ["Assurance", "Experimentation", "Vow", "March", "Offense"];
const FAIR = ["None", "DustClouds", "Foggy", "Rainy"];
const record = process.argv[2];
if (!record) {
  throw new Error("Where does the record go? node season.mjs ../../out/trial/season.log");
}
const read = async (path) => (await call("get_value", { path, depth: 0 })).value;
const state = () => call("game_state", {});

async function fairMoon(last) {
  const weather = {};
  const levels = await read("StartOfRound.Instance.levels.Length");
  for (let i = 0; i < levels; i++) {
    const name = await read(`StartOfRound.Instance.levels[${i}].PlanetName`);
    const moon = MOONS.find((m) => name.includes(m));
    if (moon) {
      weather[moon] = await read(`StartOfRound.Instance.levels[${i}].currentWeather`);
    }
  }
  const fair = MOONS.filter((m) => FAIR.includes(weather[m]));
  const moon = fair.find((m) => !last.includes(m)) ?? fair[0] ?? "Experimentation";
  return { moon, weather: weather[moon] };
}

const halt = record + ".stop";
while (!fs.existsSync(halt)) {
  const before = await state();
  const next = before.daysLeft <= 0 ? { moon: "company", weather: "None" } : await fairMoon(before.moon);
  const log = record.replace(/\.log$/, `-day${before.daysPlayed + 1}-${next.moon.toLowerCase()}.log`);
  const day = spawnSync("node", [fileURLToPath(new URL("day.mjs", import.meta.url)), next.moon], { encoding: "utf8" });
  fs.writeFileSync(log, day.stdout + day.stderr);
  if (day.status !== 0) {
    throw new Error(`The day on ${next.moon} stopped: ${day.stderr.slice(0, 600)}`);
  }
  const after = await state();
  const dead = / dead /.test(day.stdout) ? ", the bot died" : "";
  const line = `day ${before.daysPlayed + 1} ${next.moon} (${next.weather}): ship ${before.shipScrap.value} -> ${after.shipScrap.value}${dead}; quota ${before.quotasDone + 1} of ${before.quota}, then quota ${after.quotasDone + 1} of ${after.quota}, ${after.daysLeft} days left, credits ${after.credits}`;
  fs.appendFileSync(record, line + "\n");
  console.log(line);
  if (after.quotasDone < before.quotasDone || after.daysPlayed < before.daysPlayed) {
    console.log("Fired");
    break;
  }
}
