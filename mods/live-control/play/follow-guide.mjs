// Lands and does what the route guide says and nothing else, with a picture at every stop, until it says the day is done.
//   node follow-guide.mjs <moon, as the terminal takes it> <new folder for the pictures>
// From orbit it flies there and lands; on that moon already, it goes on with the day.
// It needs the route guide in the bot's game. The player can't die on this day: it checks the guide, not the player.
import fs from "node:fs";
import path from "node:path";
import { call } from "./live.mjs";
import { shown } from "./guide-view.mjs";
import { flyTo, pause, pullLever, read, state, waitFor } from "./ship.mjs";

const [moon, target] = process.argv.slice(2);
if (!moon || !target) {
  throw new Error("node follow-guide.mjs <moon> <new folder>");
}
const folder = path.resolve(target);
if (fs.existsSync(folder)) {
  throw new Error(`${folder} is there already; name a new one`);
}
fs.mkdirSync(folder, { recursive: true });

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

/** What the guide shows, or null while it shows nothing. The course is read in one call, as the guide makes a new one several times a second. */
async function guide() {
  return shown(await read(`${GUIDE}.Course`, 5, 1000), await read(`${GUIDE}.Words`, 1));
}

/** Steps into the elevator at the end of the walk, having called it when it is on the other floor, and rides it. */
async function ride() {
  const lift = "RoundManager.Instance.currentMineshaftElevator";
  const height = async (point) => (await read(`${lift}.${point}.position`)).y;
  const feet = async () => (await read("StartOfRound.Instance.localPlayerController.transform.position")).y;
  const settled = async (down) => {
    for (let waited = 0; waited < 40; waited++) {
      if ((await read(`${lift}.elevatorFinishedMoving`)) && (await read(`${lift}.elevatorMovingDown`)) === down) {
        return true;
      }
      await pause(1);
    }
    return false;
  };
  const top = await height("elevatorTopPoint");
  const bottom = await height("elevatorBottomPoint");
  const isBelow = async () => Math.abs((await feet()) - bottom) < Math.abs((await feet()) - top);
  const below = await isBelow();
  if ((await read(`${lift}.elevatorMovingDown`)) !== below) {
    await call("call_function", { path: `${lift}.CallElevator`, arguments: [below] });
  }
  if (!(await settled(below))) {
    return { Ok: false, Why: "the elevator didn't come" };
  }
  await pause(2);
  const inside = await read(`${lift}.elevatorInsidePoint.position`);
  const stepped = await call("walk_to", { x: inside.x, y: inside.y, z: inside.z, within: 0.6, straight: true });
  if (!stepped.Ok) {
    return { Ok: false, Why: `not in the elevator: ${stepped.Why}` };
  }
  await call("call_function", { path: `${lift}.PressElevatorButton` });
  if (!(await settled(!below))) {
    return { Ok: false, Why: "the elevator didn't arrive" };
  }
  await pause(2);
  return (await isBelow()) === below ? { Ok: false, Why: "the elevator went without the player" } : { Ok: true };
}

async function follow(now) {
  const [x, y, z] = now.end;
  switch (now.to) {
    case "WayIn":
    case "WayOut":
      return call("go_through", { entrance: now.door });
    case "Scrap": {
      const walked = await call("walk_to", { x, y, z, within: 1.5 });
      return walked.Ok ? call("grab", { name: now.thing }) : walked;
    }
    case "Lift": {
      const walked = await call("walk_to", { x, y, z, within: 2.5 });
      return walked.Ok ? ride() : walked;
    }
    case "Ship": {
      const walked = await call("walk_to", { x, y, z, within: 1 });
      return walked.Ok ? call("drop_all") : walked;
    }
    default:
      throw new Error(`The guide names a stop this script doesn't know: ${now.to}`);
  }
}

const before = await state();
const there = before.phase === "landed" && before.moon.toLowerCase().includes(moon.toLowerCase());
if (!there && before.phase !== "orbit") {
  throw new Error(`The day starts in orbit or on ${moon}, and the ship is not: ${before.phase}, ${before.moon}`);
}
if (!there) {
  await flyTo(moon);
}
const MORTAL = "StartOfRound.Instance.allowLocalPlayerDeath";
const mortal = await read(MORTAL);
await call("set_value", { path: MORTAL, value: false });
try {
  await day();
} finally {
  await call("set_value", { path: MORTAL, value: mortal });
}

async function day() {
  if (!there) {
    await pullLever();
    await waitFor("landed", 90);
  }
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
}
