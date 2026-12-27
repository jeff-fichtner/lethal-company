// One fair day: flies to a moon, lands, lets the fair player work, takes off once it is aboard for good.
// node fair-day.mjs <moon> [folder for pictures and the day's log] [part of the day to be aboard by] [entrance]
import fs from "node:fs";
import path from "node:path";
import { call } from "./live.mjs";
import { pause } from "./ship.mjs";

export const run = (from = 0) => call("fair_run", { from });

/** Waits for a phase of the ship, by the player's own screens. Tells whether the crew was fired meanwhile, and takes pictures of it into the folder. */
export async function until(phase, seconds, folder) {
  let fired = false;
  // The ship is in orbit for the game only once the crew's firing has run its course.
  for (let waited = 0; waited < seconds; waited += 2) {
    const now = await run();
    if (now.fired) {
      fired = true;
      await picture(folder, `fired-${String(waited).padStart(3, "0")}`);
    }
    if (now.phase === phase && !now.fired) {
      return { ...now, fired };
    }
    await pause(2);
  }
  throw new Error(`Still ${(await run()).phase} after ${seconds} s, not ${phase}`);
}

export async function picture(folder, name) {
  if (folder) {
    fs.mkdirSync(folder, { recursive: true });
    fs.writeFileSync(path.join(folder, `${name}.jpg`), (await call("screenshot")).picture);
  }
}

export async function playDay({ moon, folder, aboard = 0.6, entrance = 0, fetch = false, enough, tell = console.log, over: whenOver, stranded }) {
  await call("fair_ship", { act: "fly", moon });
  await call("fair_ship", { act: "land" });
  const landed = await until("landed", 120);
  tell(`landed on ${landed.moon} at ${landed.time}`);
  await pause(4);
  await picture(folder, "1-landed");
  await call("fair_day", { aboard, entrance, fetch, enough });
  let line = 0;
  let shots = 1;
  let restarts = 0;
  let shotAt = Date.now();
  for (;;) {
    const now = await run(line);
    now.told.forEach((t) => tell(`  ${t}`));
    line = now.lines;
    if (Date.now() - shotAt > 45_000 && shots < 14 && now.alive) {
      shotAt = Date.now();
      await picture(folder, `${++shots}-${now.time.replace(":", "")}`);
    }
    if (now.broke && now.alive && now.phase === "landed" && !now.aboard && restarts < 3) {
      // An error in the player's own code: it sets to work again from where it stands.
      restarts++;
      await call("fair_day", { aboard, entrance, enough });
      line = 0;
      continue;
    }
    if (!now.busy || now.phase === "orbit") {
      break;
    }
    await pause(3);
  }
  const over = await run();
  await whenOver?.();
  const left = over.alive && over.phase === "landed" && !over.aboard;
  if (left) {
    // Nobody reaches the lever: the ship leaves by itself at midnight.
    tell(`  ${over.time} alive, but not aboard`);
    await stranded?.();
  } else if (over.alive && over.phase === "landed") {
    await picture(folder, "home");
    await call("fair_ship", { act: "take_off" });
  }
  const end = await until("orbit", left ? 1200 : 240, folder);
  await pause(12);
  return { ...(await run()), alive: over.alive && !left, healthThen: over.health, startedWith: landed.ship.value, fired: end.fired, endedAt: end.time };
}

if (process.argv[1].endsWith("fair-day.mjs")) {
  const [moon, folder, aboard, entrance, fetch] = process.argv.slice(2);
  if (!moon) {
    throw new Error("Which moon? node fair-day.mjs experimentation");
  }
  const { told, ...end } = await playDay({ moon, folder, aboard: aboard ? Number(aboard) : undefined, entrance: entrance ? Number(entrance) : undefined, fetch: fetch === "fetch" });
  console.log(JSON.stringify(end));
}
