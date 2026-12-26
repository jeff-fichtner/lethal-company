// What every script that plays a day does with the ship: fly, land, take off, and wait for it.
import { call } from "./live.mjs";

export const pause = (seconds) => new Promise((done) => setTimeout(done, seconds * 1000));

/** A value in the game by its path; null when there is none. */
export const read = async (path, depth = 0, limit = 50) => (await call("get_value", { path, depth, limit })).value ?? null;

export const state = () => call("game_state", {});

export async function waitFor(phase, seconds) {
  for (let waited = 0; waited < seconds; waited++) {
    if ((await state()).phase === phase) {
      return;
    }
    await pause(1);
  }
  throw new Error(`Still ${(await state()).phase} after ${seconds} s, not ${phase}`);
}

export async function pullLever() {
  const walked = await call("walk_to", { x: 8.3, y: 0.8, z: -14.3, within: 0.4, straight: true });
  const used = await call("use", { name: "StartGameLever" });
  if (!used.Ok) {
    throw new Error(`The lever wasn't pulled: ${used.Why} (walked: ${walked.Why})`);
  }
}

export async function flyTo(moon) {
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
