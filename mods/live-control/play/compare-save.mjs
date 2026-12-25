// Sets a save file's values beside what the running game holds. No game and no files here, so it can be tested alone.

const NEAR = 1;

/** The items of a save: its four lists run in step, but values are kept for scrap only and details for some kinds only. */
export function savedItems(values, kinds) {
  const worth = [...(values.shipScrapValues ?? [])];
  const details = [...(values.shipItemSaveData ?? [])];
  return (values.shipGrabbableItemIDs ?? []).map((kind, i) => {
    const known = kinds.get(kind);
    if (!known) {
      throw new Error(`The save has an item of kind ${kind}, and none of that kind is in the game's ship`);
    }
    return {
      kind,
      name: known.name,
      value: known.scrap ? worth.shift() : undefined,
      detail: known.detailed ? details.shift() : undefined,
      at: [values.shipGrabbableItemPos[i].x, values.shipGrabbableItemPos[i].y, values.shipGrabbableItemPos[i].z],
    };
  });
}

const told = (item) => `${item.name}${item.value === undefined ? "" : ` ${item.value}`}${item.detail === undefined ? "" : ` [${item.detail}]`}`;
const same = (a, b) => a.kind === b.kind && a.value === b.value && a.detail === b.detail;
// The height isn't compared: an item falls to the floor once it is loaded.
const apart = (a, b) => Math.hypot(a.at[0] - b.at[0], a.at[2] - b.at[2]);

/** One row for each thing: { what, saved, game, ok }. */
export function compareSave(values, ship) {
  const rows = [];
  const row = (what, saved, game) => rows.push({ what, saved, game, ok: saved === game });
  row("credits", values.GroupCredits + (values.Reimburse ?? 0), ship.credits);
  row("quota", values.ProfitQuota, ship.quota);
  row("filled", values.QuotaFulfilled, ship.filled);
  row("quotas met", values.QuotasPassed, ship.quotasMet);
  row("time left", values.DeadlineTime, ship.timeLeft);
  row("moon", values.CurrentPlanetID, ship.moon);
  row("seed", values.RandomSeed, ship.seed);

  const kinds = new Map(ship.items.map((i) => [i.kind, { name: i.name, scrap: i.value !== undefined, detailed: i.detail !== undefined }]));
  const inGame = [...ship.items];
  const missing = (values.shipGrabbableItemIDs ?? []).filter((kind) => !kinds.has(kind));
  if (missing.length > 0) {
    // Without its kind, which value belongs to which item can't be told.
    rows.push({ what: "items", saved: `kinds ${missing.join(", ")}`, game: "not in the ship", ok: false });
  } else {
    for (const item of savedItems(values, kinds)) {
      const match = inGame.filter((i) => same(i, item)).sort((a, b) => apart(a, item) - apart(b, item))[0];
      if (match) {
        inGame.splice(inGame.indexOf(match), 1);
      }
      const far = match ? apart(match, item) : undefined;
      rows.push({ what: "item", saved: told(item), game: !match ? "not there" : far <= NEAR ? told(match) : `${told(match)}, ${far.toFixed(1)} m away`, ok: far !== undefined && far <= NEAR });
    }
    for (const extra of inGame) {
      rows.push({ what: "item", saved: "not there", game: told(extra), ok: false });
    }
  }
  const names = new Map(ship.bought.map((b) => [b.kind, b.name]));
  for (const kind of values.UnlockedShipObjects ?? []) {
    rows.push({ what: "bought", saved: names.get(kind) ?? `kind ${kind}`, game: names.has(kind) ? names.get(kind) : "not there", ok: names.delete(kind) });
  }
  for (const name of names.values()) {
    rows.push({ what: "bought", saved: "not there", game: name, ok: false });
  }
  return rows;
}

export function table(rows) {
  return ["| | In the save | In the game | Same |", "|---|---|---|---|", ...rows.map((r) => `| ${r.what} | ${r.saved} | ${r.game} | ${r.ok ? "yes" : "**no**"} |`)].join("\n");
}
