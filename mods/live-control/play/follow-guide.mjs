// Lands and does what the route guide says and nothing else, with a picture at every stop, until it says the day is done.
//   node follow-guide.mjs <moon, as the terminal takes it> <new folder for the pictures>
// It needs the route guide in the bot's game. The player can't die on this day: it checks the guide, not the player.
import fs from "node:fs";
import path from "node:path";
import { call } from "./live.mjs";

const [moon, target] = process.argv.slice(2);
if (!moon || !target) {
  throw new Error("node follow-guide.mjs <moon> <new folder>");
}
const folder = path.resolve(target);
if (fs.existsSync(folder)) {
  throw new Error(`${folder} is there already; name a new one`);
}
fs.mkdirSync(folder, { recursive: true });

const pause = (seconds) => new Promise((done) => setTimeout(done, seconds * 1000));
const read = async (at, depth = 0) => (await call("get_value", { path: at, depth })).value;
const state = () => call("game_state");
const GUIDE = "Route.Guide.GuidePlugin";
const lines = [];

function say(text) {
  lines.push(text);
  console.log(text);
  fs.writeFileSync(path.join(folder, "day.txt"), `${lines.join("\n")}\n`);
}

let pictures = 0;
async function picture(name) {
  const file = `${String(++pictures).padStart(2, "0")}-${name}.jpg`;
  fs.writeFileSync(path.join(folder, file), (await call("screenshot")).picture);
  return file;
}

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
  await call("walk_to", { x: 8.3, y: 0.8, z: -14.3, within: 0.4, straight: true });
  const used = await call("use", { name: "StartGameLever" });
  if (!used.Ok) {
    throw new Error(`The lever wasn't pulled: ${used.Why}`);
  }
}

/** What the guide shows: the next stop with its place, and the panel's words; null while there is none. */
async function guide() {
  if ((await read(`${GUIDE}.Words`)) === null) {
    return null;
  }
  const words = await Promise.all(["Now", "Next", "Why"].map((row) => read(`${GUIDE}.Words.${row}`)));
  const legs = await read(`${GUIDE}.Course.Legs.Count`);
  if (legs === 0) {
    return { words, legs };
  }
  const leg = `${GUIDE}.Course.Legs[0]`;
  const corners = await read(`${leg}.Walk.Corners.Length`);
  const end = await Promise.all(["X", "Y", "Z"].map((axis) => read(`${leg}.Walk.Corners[${corners - 1}].${axis}`)));
  const to = String(await read(`${leg}.To`));
  return {
    words,
    legs,
    to,
    end,
    thing: to === "Scrap" ? await read(`${leg}.Thing.Piece.Name`) : null,
    door: to === "WayIn" || to === "WayOut" ? await read(`${leg}.Door.Number`) : null,
  };
}

async function follow(now) {
  const [x, y, z] = now.end;
  switch (now.to) {
    case "WayIn":
    case "WayOut":
      return call("go_through", { entrance: now.door });
    case "Scrap": {
      const walked = await call("walk_to", { x, y, z, within: 1.5 });
      const got = await call("grab", { name: now.thing });
      return { Ok: got.Ok, Why: `${got.Why}; walked: ${walked.Why}` };
    }
    case "Lift":
      return call("walk_to", { x, y, z, within: 0.8 });
    case "Ship": {
      await call("walk_to", { x, y, z, within: 1 });
      return call("drop_all");
    }
    default:
      throw new Error(`The guide names a stop this script doesn't know: ${now.to}`);
  }
}

if (!(await state()).moon.toLowerCase().includes(moon.toLowerCase())) {
  await call("terminal", { commands: `${moon}; confirm` });
  await pause(3);
  while (await read("StartOfRound.Instance.travellingToNewLevel")) {
    await pause(1);
  }
}
await call("set_value", { path: "StartOfRound.Instance.allowLocalPlayerDeath", value: false });
await pullLever();
await waitFor("landed", 90);
const start = await state();
say(`${start.moon}, weather ${start.weather}, seed ${start.seed}`);

let failed = 0;
for (let step = 0; step < 80; step++) {
  let now = null;
  for (let tries = 0; tries < 60 && now === null; tries++) {
    now = await guide();
    if (now === null) {
      await pause(0.5);
    }
  }
  const { time, phase } = await state();
  if (now === null || phase !== "landed") {
    say(`${time} no guide (${phase})`);
    break;
  }
  if (now.legs === 0) {
    say(`${time} ${now.words.join(" | ")} [${await picture("done")}]`);
    break;
  }
  const [x, y, z] = now.end;
  await call("look_at", { x, y, z });
  await pause(0.8);
  const shot = await picture(now.to);
  await call("stop");
  const done = await follow(now);
  say(`${time} ${now.words.join(" | ")} [${shot}] ${done.Ok ? "done" : `FAILED: ${done.Why}`}`);
  failed = done.Ok ? 0 : failed + 1;
  if (failed === 4) {
    say("Stopped after four failures in a row");
    break;
  }
  await pause(0.6);
}
const end = await state();
say(`Aboard: ${end.shipScrap.count} pieces worth ${end.shipScrap.value}`);
