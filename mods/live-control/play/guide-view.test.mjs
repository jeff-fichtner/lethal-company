// node --test guide-view.test.mjs
import assert from "node:assert/strict";
import { test } from "node:test";
import { shown } from "./guide-view.mjs";

const words = { $type: "Words", Now: "Take the Large axle", Next: "Then the main entrance", Why: "40 to the quota" };
const said = [words.Now, words.Next, words.Why];
// As get_value writes a course: what is null is left out.
const walk = { $type: "Walk", Corners: [{ X: 0, Y: -200, Z: 0.5 }, { X: 9, Y: -200, Z: 0.5 }] };
const door = { $type: "DoorPair", Number: 0 };
const course = (...legs) => ({ $type: "Course", Legs: legs, Seconds: 60 });

test("a piece is named, and its place is the end of the walk", () => {
  const leg = { To: "Scrap", Walk: walk, Thing: { Id: 7, Piece: { Name: "Large axle", Value: 40 } } };
  assert.deepEqual(shown(course(leg, { To: "Ship", Walk: walk }), words), { words: said, legs: 2, to: "Scrap", end: [9, -200, 0.5], thing: "Large axle", door: null });
});

test("the main entrance is door 0", () => {
  assert.equal(shown(course({ To: "WayIn", Walk: walk, Door: door }), words).door, 0);
});

test("no stops left is the end of the day, not a guide without a course", () => {
  assert.deepEqual(shown(course(), words), { words: said, legs: 0 });
});

test("nothing shown is null", () => {
  assert.equal(shown(null, null), null);
  assert.equal(shown(course(), null), null);
});
