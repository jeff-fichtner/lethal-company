import assert from "node:assert/strict";
import { test } from "node:test";
import { enoughToday, moonsOn, nextStop, shopping } from "./fair-choices.mjs";

const SCREEN = `Welcome to the exomoons catalogue.

* The Company building   //   Buying at 30%.

* Experimentation
* Assurance (Stormy)
* Vow (Foggy)

* Offense
* March (Eclipsed)`;

test("the best moon with fair weather is picked", () => {
  assert.equal(moonsOn(SCREEN).moon, "Experimentation");
  assert.equal(moonsOn(SCREEN.replace(" (Stormy)", "")).moon, "Assurance");
  assert.throws(() => moonsOn("nothing here"));
});

const ship = (value) => ({ daysLeft: 1, quota: 130, sold: 0, buyingRate: 0.77, credits: 60, ship: { value } });

test("it sells once the quota is met at today's rate, and on the last day in any case", () => {
  assert.equal(nextStop(ship(150)).sell, 0);
  assert.equal(nextStop(ship(180)).sell, 133);
  assert.equal(nextStop({ ...ship(20), daysLeft: 0, buyingRate: 1 }).sell, 133);
});

test("a lamp is bought when there is none and money for it", () => {
  assert.deepEqual(shopping({ credits: 60, tools: [] }), ["pro flashlight"]);
  assert.deepEqual(shopping({ credits: 60, tools: ["Pro-flashlight"] }), []);
  assert.deepEqual(shopping({ credits: 20, tools: [] }), []);
});

test("a day has to bring what the quota still lacks, and nothing once that is aboard", () => {
  assert.equal(enoughToday({ quota: 130, sold: 0, ship: { value: 60 } }), 75);
  assert.equal(enoughToday({ quota: 130, sold: 0, ship: { value: 140 } }), 0);
});
