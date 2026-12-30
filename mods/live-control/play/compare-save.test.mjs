// node --test compare-save.test.mjs
import assert from "node:assert/strict";
import { test } from "node:test";
import { compareSave, table } from "./compare-save.mjs";

const at = (x, z) => ({ x, y: 0.5, z });
const save = (change = {}) => ({
  GroupCredits: 5000, Reimburse: 0, ProfitQuota: 500, QuotaFulfilled: 120, QuotasPassed: 3, DeadlineTime: 2186, CurrentPlanetID: 9, RandomSeed: 1234,
  // A shovel between two pieces of scrap: it has no value, and only the shotgun has a detail.
  shipGrabbableItemIDs: [7, 10, 59], shipGrabbableItemPos: [at(3, -15), at(4, -15), at(5, -15)], shipScrapValues: [100, 40], shipItemSaveData: [2],
  UnlockedShipObjects: [0, 5],
  ...change,
});
const ship = (change = {}) => ({
  credits: 5000, quota: 500, filled: 120, quotasMet: 3, timeLeft: 2186, moon: 9, seed: 1234,
  items: [
    { kind: 59, name: "Shotgun", value: 40, detail: 2, at: [5, 0.2, -15] },
    { kind: 7, name: "Apparatus", value: 100, at: [3, 0.2, -15] },
    { kind: 10, name: "Shovel", at: [4, 0.2, -15] },
  ],
  bought: [{ kind: 0, name: "Orange suit" }, { kind: 5, name: "Teleporter" }],
  ...change,
});
const wrong = (rows) => rows.filter((r) => !r.ok).map((r) => `${r.what}: ${r.saved} / ${r.game}`);

test("a save the game took as it is has no differences", () => {
  const rows = compareSave(save(), ship());
  assert.deepEqual(wrong(rows), []);
  assert.equal(rows.length, 12);
});

test("each plain value that differs is named", () => {
  assert.deepEqual(wrong(compareSave(save(), ship({ credits: 60, seed: 5 }))), ["credits: 5000 / 60", "seed: 1234 / 5"]);
});

test("a refund in the save is part of the credits the game adds up", () => {
  assert.deepEqual(wrong(compareSave(save({ GroupCredits: 4900, Reimburse: 100 }), ship())), []);
});

test("an item with another value is missing and one too many", () => {
  const items = ship().items.map((i) => (i.kind === 7 ? { ...i, value: 80 } : i));
  assert.deepEqual(wrong(compareSave(save(), ship({ items }))), ["item: Apparatus 100 / not there", "item: not there / Apparatus 80"]);
});

test("a shotgun with other shells is not the same", () => {
  const items = ship().items.map((i) => (i.kind === 59 ? { ...i, detail: 0 } : i));
  assert.equal(wrong(compareSave(save(), ship({ items }))).length, 2);
});

test("an item that lies elsewhere is told with how far", () => {
  const items = ship().items.map((i) => (i.kind === 10 ? { ...i, at: [4, 0, -11] } : i));
  assert.deepEqual(wrong(compareSave(save(), ship({ items }))), ["item: Shovel / Shovel, 4.0 m away"]);
});

test("a kind the game didn't load at all is told, and nothing is guessed about the others", () => {
  const items = ship().items.filter((i) => i.kind !== 10);
  assert.deepEqual(wrong(compareSave(save(), ship({ items }))), ["items: kinds 10 / not in the ship"]);
});

test("furniture is compared both ways", () => {
  const bought = [{ kind: 0, name: "Orange suit" }, { kind: 6, name: "Loud horn" }];
  assert.deepEqual(wrong(compareSave(save(), ship({ bought }))), ["bought: kind 5 / not there", "bought: not there / Loud horn"]);
});

test("an empty ship is fine", () => {
  const values = save({ shipGrabbableItemIDs: undefined, shipGrabbableItemPos: undefined, shipScrapValues: undefined, shipItemSaveData: undefined });
  assert.deepEqual(wrong(compareSave(values, ship({ items: [] }))), []);
});

test("the table marks what differs", () => {
  assert.match(table(compareSave(save(), ship({ quota: 1 }))), /\| quota \| 500 \| 1 \| \*\*no\*\* \|/);
});
