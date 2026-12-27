// A fair game, day after day until the crew is fired: picks a moon by the weather on the terminal, buys what is missing, works the day, sells
// at the Company once what is aboard meets the quota, saves each night. Everything goes into one folder.
// node fair-season.mjs <folder> <save file 1-3> [most days]        stops between two days when <folder>/stop exists
import fs from "node:fs";
import path from "node:path";
import { botGame, call } from "./live.mjs";
import { pause } from "./ship.mjs";
import { picture, playDay, run, until } from "./fair-day.mjs";
import { moonsOn, nextStop, shopping } from "./fair-choices.mjs";

const [target, file, most = "999"] = process.argv.slice(2);
if (!target || !file) {
  throw new Error("Where to, and which save? node fair-season.mjs ../../out/runs/practice/s1 3");
}
const folder = path.resolve(target);
fs.mkdirSync(path.join(folder, "saves"), { recursive: true });
const tell = (line) => {
  fs.appendFileSync(path.join(folder, "log.txt"), `${line}\n`);
  console.log(line);
};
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
  await pause(15);
}

for (let day = 1; day <= Number(most) && !fs.existsSync(path.join(folder, "stop")); day++) {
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
    const spent = before.credits - (await run()).credits;
    const end = await playDay({ moon, folder: path.join(folder, `day-${day}`), fetch: spent > 0, tell });
    tell(`   ${end.alive ? "alive" : "died"} on ${end.moon}, aboard ${end.startedWith} -> ${end.ship.value}`);
  }
  const after = await run();
  tell(`   quota ${after.quotasDone + 1} of ${after.quota}, ${after.daysLeft} days left, ship ${after.ship.count} worth ${after.ship.value}, credits ${after.credits}`);
  if (after.daysPlayed < before.daysPlayed || (before.daysLeft <= 0 && after.quotasDone <= before.quotasDone)) {
    tell("FIRED");
    await picture(folder, "fired");
    break;
  }
  const saved = await call("save_game");
  fs.copyFileSync(path.join(botGame, "saves", `LCSaveFile${file}`), path.join(folder, "saves", `after-${day}`));
  tell(`   saved: ${JSON.stringify(saved).slice(0, 120)}`);
}
