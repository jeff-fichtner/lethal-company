// Plays one day with the bots of Lethal Bots: lands, stays aboard while they work, and takes off once they are all back
// for good, dead, or the evening has come. node day.mjs <moon, as the terminal takes it>
import fs from "node:fs";
import { call } from "./live.mjs";

const EVENING = 0.8;
const loaderLog = new URL("../../../out/bot-game/BepInEx/LogOutput.log", import.meta.url);
const pause = (seconds) => new Promise((done) => setTimeout(done, seconds * 1000));
const read = async (path, depth = 0) => (await call("get_value", { path, depth })).value;
const state = () => call("game_state", {});

async function waitFor(phase, seconds) {
  for (let waited = 0; waited < seconds; waited++) {
    if ((await state()).phase === phase) {
      return;
    }
    await pause(1);
  }
  throw new Error(`Still ${(await state()).phase} after ${seconds} s, not ${phase}`);
}

async function pullLever() {
  const walked = await call("walk_to", { x: 8.3, y: 0.8, z: -14.3, within: 0.4, straight: true });
  const used = await call("use", { name: "StartGameLever" });
  if (!used.Ok) {
    throw new Error(`The lever wasn't pulled: ${used.Why} (walked: ${walked.Why})`);
  }
}

async function flyTo(moon) {
  // The terminal calls the Company's moon by its owner.
  const name = moon.toLowerCase() === "company" ? "gordion" : moon.toLowerCase();
  const orbits = async () => (await state()).moon.toLowerCase().includes(name);
  if (!(await orbits())) {
    const answer = await call("terminal", { commands: `${moon}; confirm` });
    for (let waited = 0; waited < 20 && !(await orbits()); waited++) {
      await pause(1);
    }
    if (!(await orbits())) {
      throw new Error(`The ship didn't go to ${moon}: ${JSON.stringify(answer.screens.at(-1))}`);
    }
    while (await read("StartOfRound.Instance.travellingToNewLevel")) {
      await pause(1);
    }
  }
}

async function bots() {
  const players = [];
  for (let i = 1; i < 4; i++) {
    const at = `StartOfRound.Instance.allPlayerScripts[${i}]`;
    const dead = await read(`${at}.isPlayerDead`);
    if (!dead && !(await read(`${at}.isPlayerControlled`))) {
      continue;
    }
    const ai = `LethalBots.Managers.LethalBotManager.Instance.AllLethalBotAIs[${i}]`;
    const place = await read(`${at}.transform.position`);
    const doing = dead ? "dead" : (await read(`${ai}.State`, 1)).$type.split(".").pop().replace("State", "");
    const ship = await read(`${at}.isInHangarShipRoom`);
    const inside = await read(`${at}.isInsideFactory`);
    players.push({
      name: await read(`${at}.playerUsername`),
      dead,
      ship,
      waiting: !dead && ship && doing === "ChillAtShip",
      text: `${dead ? "dead" : inside ? "inside" : ship ? "aboard" : "outside"} ${[place.x, place.y, place.z].map(Math.round)} hp${await read(`${at}.health`)} ${doing}`,
    });
  }
  return players;
}

let seen = fs.readFileSync(loaderLog, "utf8").length;
const moon = process.argv[2];
if (!moon) {
  throw new Error("Which moon? node day.mjs assurance");
}
await flyTo(moon);
await pullLever();
await waitFor("landed", 90);
await call("call_function", { path: "HUDManager.Instance.AddTextToChatOnServer", arguments: ["I will man the ship", 0] });
const start = await state();
console.log(`${start.moon}, weather ${start.weather}, seed ${start.seed}, ${start.daysLeft} days left, ship holds ${start.shipScrap.value}`);

let home = 0;
for (;;) {
  const now = await state();
  const log = fs.readFileSync(loaderLog, "utf8");
  for (const line of log.slice(seen).split("\n").filter((l) => l.includes("Route planner]"))) {
    console.log(`    ${line.split("Route planner]")[1].trim()}`);
  }
  seen = log.length;
  const all = await bots();
  console.log(`${now.time} sold ${now.sold} ship ${now.shipScrap.count} worth ${now.shipScrap.value} | ${all.map((b) => b.text).join(" | ")}`);
  // At the Company the day isn't over before the quota is, as long as there is something left to sell.
  const selling = now.moon.includes("Gordion") && now.sold < now.quota && now.shipScrap.count > 0;
  home = !selling && all.every((b) => b.dead || b.waiting) ? home + 1 : 0;
  // A bot sets out again after a few seconds aboard unless its day is over.
  if (home >= 3 || now.dayPart > EVENING || now.phase !== "landed") {
    break;
  }
  await pause(7);
}
if ((await state()).phase === "landed") {
  await pullLever();
}
await waitFor("orbit", 120);
await pause(12);
const end = await state();
console.log(`In orbit: ship holds ${end.shipScrap.count} worth ${end.shipScrap.value}, ${end.daysLeft} days left, sold ${end.sold} of ${end.quota}, credits ${end.credits}`);
