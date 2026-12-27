// What the fair player decides in orbit, from the terminal and the ship's own screens.

// Best first.
const MOONS = ["Assurance", "Experimentation", "Vow", "March", "Offense"];
// Rain makes quicksand.
const FAIR = ["clear", "Foggy"];
const LAMP = "pro flashlight";
const LAMP_COSTS = 28;

/** Picks the moon from the terminal's list: the best one with fair weather, another one than the last where it can. */
export function moonsOn(screen, last) {
  const weather = {};
  for (const line of screen.split("\n")) {
    const found = line.match(/^\W*([A-Za-z]+)\b[^(]*(?:\((\w+)\))?/);
    const moon = found && MOONS.find((m) => m === found[1]);
    if (moon) {
      weather[moon] = found[2] ?? "clear";
    }
  }
  const known = MOONS.filter((m) => weather[m]);
  if (known.length === 0) {
    throw new Error(`The terminal lists no moon to work on: ${screen}`);
  }
  const fair = known.filter((m) => FAIR.includes(weather[m]));
  const moon = fair[0] ?? known[0];
  return { moon, weather: weather[moon], last };
}

/** Sells once what is aboard meets the quota at today's rate, and on the last day whatever there is. */
export function nextStop({ daysLeft, quota, sold, ship, buyingRate, credits }) {
  const missing = quota - sold;
  const brings = Math.floor(ship.value * buyingRate);
  if (daysLeft > 0 && brings < missing + 5) {
    return { sell: 0 };
  }
  // A little more buys the lamp for the next days.
  const wanted = Math.max(missing + 3, 1) + Math.max(0, LAMP_COSTS + 5 - credits);
  return { sell: wanted, why: `to the Company with ${ship.value} aboard at ${Math.round(buyingRate * 100)}% for ${missing} still to sell, ${daysLeft} days left` };
}

/** What is missing aboard and can be paid. */
export function shopping({ credits, tools }) {
  return credits >= LAMP_COSTS && !tools.some((t) => /flashlight/i.test(t)) ? [LAMP] : [];
}

/** What a day has to bring: with the quota's worth aboard (at the last day's full price), no more risk is taken. */
export function enoughToday({ quota, sold, ship }) {
  return Math.max(0, quota - sold + 5 - ship.value);
}
