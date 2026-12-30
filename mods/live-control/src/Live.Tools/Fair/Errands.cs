using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Live.Tools.Thinking;
using UnityEngine;

namespace Live.Tools.Fair
{
    /// <summary>Work outside the building: fetching what was ordered, and selling at the Company.</summary>
    internal static class Errands
    {
        // The Company's moon has no walkable map, and the ship stands in the same place every time: out of its door, along
        // the deck, off it beside the ladder, around the containers to the counter.
        private static readonly Vector3[] Down =
        {
            new Vector3(-1f, 0, -14), new Vector3(-7.2f, 0, -14), new Vector3(-7.2f, 0, -17.4f), new Vector3(-5.4f, 0, -17.5f),
            new Vector3(-5.3f, 0, -21), new Vector3(-14, 0, -24), new Vector3(-27, 0, -31.2f),
        };

        // To the ship's ladder from its side: a crate stands before it.
        private static readonly Vector3 Beside = new Vector3(-7.1f, 0, -21);
        private static readonly Vector3 Foot = new Vector3(-7.1f, 0, -17.5f);

        /// <summary>Takes the tools lying aboard along.</summary>
        public static IEnumerator Equip(Action<string> tell)
        {
            foreach (var tool in Eyes.Tools(Here.Round.middleOfShipNode.position, 9).Where(t => t.isInShipRoom))
            {
                if (Here.FreeSlots < 2 || Here.Carried.Any(c => c.GetType() == tool.GetType()))
                {
                    continue;
                }
                var end = new Outcome();
                yield return Moves.Grab(tool, end);
                tell($"takes the {tool.itemProperties.itemName} along: {end.Why}");
            }
        }

        /// <summary>Waits for the drop ship, opens it and takes what was ordered.</summary>
        public static IEnumerator Fetch(Action<string> tell, Func<string?> stop)
        {
            var ship = Eyes.Fixture<ItemDropship>();
            var until = Time.time + 75;
            while (Here.Alive && ship != null && !ship.shipLanded && Time.time < until)
            {
                yield return new WaitForSeconds(0.5f);
            }
            if (ship == null || !ship.shipLanded)
            {
                tell("no drop ship came");
                yield break;
            }
            var end = new Outcome();
            var trigger = ship.triggerScript;
            var at = trigger.transform.position;
            var open = new Outcome();
            // Its hatch opens from one side; the side one comes from is tried first.
            foreach (var turn in new[] { 0, 60, -60, 120, -120, 180 })
            {
                var towards = Here.Feet - at;
                towards.y = 0;
                var spot = Paths.Floor(at + (Quaternion.Euler(0, turn, 0) * towards.normalized * 1.8f) + (Vector3.down * 2), 3);
                if (spot == null)
                {
                    tell($"no floor beside the drop ship at {at}, {turn} degrees round");
                    continue;
                }
                yield return Moves.WalkTo(spot.Value, 0.5f, end, stop);
                if (stop() is string why)
                {
                    tell($"leaves the drop ship alone: {why}");
                    yield break;
                }
                yield return Moves.Use(trigger, () => ship.shipDoorsOpened, open, 3);
                tell($"drop ship at {at}, from {Here.Feet}: {open.Why}");
                if (open.Ok || !ship.shipLanded || !Here.Alive)
                {
                    break;
                }
            }
            yield return new WaitForSeconds(2f);
            foreach (var tool in Eyes.Tools(trigger.transform.position, 14))
            {
                if (stop() is string why)
                {
                    tell($"leaves the {tool.itemProperties.itemName} there: {why}");
                    yield break;
                }
                var got = new Outcome();
                yield return Moves.Grab(tool, got, stop);
                tell($"fetched {tool.itemProperties.itemName}: {got.Why}");
            }
        }

        /// <summary>Carries scrap from the ship to the Company's counter until it brings the credits wanted.</summary>
        public static IEnumerator Sell(int wanted, Action<string> tell)
        {
            var rate = Here.Round.companyBuyingRate;
            var desk = Eyes.Fixture<DepositItemsDesk>()!;
            var brought = 0;
            yield return ToShip();
            for (var trip = 0; trip < 25 && Here.Alive; trip++)
            {
                // Chosen anew each time: a piece that can't be got at is left for another.
                var stored = Here.Stored.OrderBy(i => i.scrapValue).ToList();
                var goods = Selling.Choose(stored.Select(i => i.scrapValue).ToList(), rate, wanted - (int)(brought * rate)).Select(i => stored[i]).ToList();
                if (goods.Count == 0)
                {
                    break;
                }
                tell($"sells {goods.Count} of {stored.Count} pieces, worth {goods.Sum(g => g.scrapValue)} of {stored.Sum(g => g.scrapValue)}, at {rate:P0}");
                yield return Load(goods, stored, tell);
                if (Here.Carried.All(i => !i.itemProperties.isScrap))
                {
                    break;
                }
                var end = new Outcome();
                yield return ToDesk(end);
                if (!end.Ok)
                {
                    tell($"not at the desk: {end.Why}");
                    yield break;
                }
                // A piece that wouldn't go down is tried again after the others.
                var arms = Here.Carried.Where(i => i.itemProperties.isScrap).ToList();
                foreach (var piece in arms.Concat(arms).ToList())
                {
                    if (!Here.Alive || !Here.Carried.Contains(piece))
                    {
                        continue;
                    }
                    var put = new Outcome();
                    yield return PutOnCounter(piece, desk, put);
                    if (!put.Ok && Here.Alive && brought > 0)
                    {
                        tell($"rings first: what lies on the counter is in the way of the {piece.itemProperties.itemName}");
                        yield return Ring(tell);
                        yield return ToDesk(new Outcome());
                        yield return PutOnCounter(piece, desk, put);
                    }
                    if (put.Ok)
                    {
                        brought += piece.scrapValue;
                    }
                    else
                    {
                        tell($"the {piece.itemProperties.itemName} stays in the hand: {put.Why}");
                    }
                    yield return new WaitForSeconds(0.5f);
                }
                if (Here.Me.twoHanded)
                {
                    // Nobody climbs the ship's ladder with both hands full.
                    yield return Hands.DropScrap(new Outcome());
                }
                yield return ToShip();
            }
            if (brought > 0 || wanted == 0)
            {
                yield return Ring(tell);
                yield return ToShip();
            }
        }

        /// <summary>Puts a piece on the counter, from another side where something on it is in the way.</summary>
        private static IEnumerator PutOnCounter(GrabbableObject piece, DepositItemsDesk desk, Outcome end)
        {
            yield return Hands.Take(piece);
            foreach (var side in new[] { Vector3.zero, new Vector3(0, 0, 1.2f), new Vector3(0, 0, -1), new Vector3(0.8f, 0, 0.5f) })
            {
                if (side != Vector3.zero)
                {
                    yield return Moves.WalkStraight(Down[Down.Length - 1] + side, 0.3f, new Outcome(), 2.5f);
                }
                yield return Moves.Use(desk.triggerScript, () => !Here.Carried.Contains(piece), end, 5);
                if (end.Ok || !Here.Alive)
                {
                    yield break;
                }
            }
        }

        /// <summary>Takes the goods on the arms; where one can't be got at, what lies over it goes instead.</summary>
        private static IEnumerator Load(List<GrabbableObject> goods, List<GrabbableObject> stored, Action<string> tell)
        {
            var next = goods.OrderBy(g => g.itemProperties.twoHanded).ThenBy(g => Vector3.Distance(g.transform.position, Here.Feet));
            foreach (var piece in next.Concat(stored.Except(goods)).ToList())
            {
                if (!goods.Contains(piece) && Here.Carried.Any(i => i.itemProperties.isScrap))
                {
                    break;
                }
                if (Here.FreeSlots == 0 || Here.Me.twoHanded)
                {
                    break;
                }
                var end = new Outcome();
                yield return Moves.Grab(piece, end);
                if (!end.Ok)
                {
                    tell($"can't take the {piece.itemProperties.itemName}: {end.Why}");
                }
            }
        }

        /// <summary>Rings for the Company until the hatch opens, steps back and waits for the money.</summary>
        private static IEnumerator Ring(Action<string> tell)
        {
            var desk = Eyes.Fixture<DepositItemsDesk>()!;
            var before = Here.Clock.quotaFulfilled;
            for (var tries = 0; tries < 4 && Here.Alive && Here.Clock.quotaFulfilled == before; tries++)
            {
                yield return ToDesk(new Outcome());
                var bell = Eyes.Trigger("bell", 8);
                if (bell == null)
                {
                    tell("no bell in reach");
                    yield break;
                }
                var rung = new Outcome();
                // A big piece on the counter can lie before the bell: then from another side.
                foreach (var side in new[] { new Vector3(1.3f, 0, 0), new Vector3(0.9f, 0, 0.8f), new Vector3(1, 0, -1), new Vector3(0.7f, 0, 0.3f) })
                {
                    yield return Moves.WalkStraight(bell.transform.position + side, 0.25f, new Outcome(), 2.5f);
                    yield return Moves.Use(bell, () => desk.doorOpen, rung, 14);
                    if (rung.Ok || !Here.Alive)
                    {
                        break;
                    }
                }
                // Steps of someone running are heard behind the hatch as well.
                for (var runs = 0; runs < 8 && Here.Alive && !desk.doorOpen; runs++)
                {
                    Controls.Sprint = true;
                    yield return Run(Down[Down.Length - 1] + (Vector3.right * (runs % 2 == 0 ? 5 : 0)), desk);
                }
                if (desk.doorOpen)
                {
                    rung.Done();
                }
                // Back from the hatch, walking: whatever is behind it hears running.
                Controls.Sprint = false;
                yield return Moves.WalkStraight(Here.Feet + ((Here.Feet - desk.triggerScript.transform.position).normalized * 7), 0.6f, new Outcome(), 4);
                if (!rung.Ok)
                {
                    tell($"the bell: {rung.Why}");
                    continue;
                }
                var until = Time.time + 45;
                while (Here.Alive && Time.time < until && Here.Clock.quotaFulfilled == before)
                {
                    yield return new WaitForSeconds(0.5f);
                }
                tell($"rang: {rung.Why}; sold {Here.Clock.quotaFulfilled} of {Here.Clock.profitQuota}");
            }
        }

        private static IEnumerator Run(Vector3 to, DepositItemsDesk desk)
        {
            var until = Time.time + 3;
            while (Here.Alive && !desk.doorOpen && Time.time < until && Moves.Flat(Here.Feet, to) > 0.6f)
            {
                Controls.WalkTowards(to);
                Controls.Sprint = true;
                yield return null;
            }
            Controls.Stand();
        }

        private static IEnumerator ToDesk(Outcome end)
        {
            var desk = Eyes.Fixture<DepositItemsDesk>();
            if (desk == null)
            {
                end.Failed("there is no desk here");
                yield break;
            }
            var from = Here.OnShip || Here.Feet.y > -1f ? 0 : Down.Length - 2;
            foreach (var corner in Down.Skip(from))
            {
                // Loaded, on foot: running before the counter angers what is behind it.
                yield return Moves.WalkStraight(corner, 0.45f, end, 20);
            }
        }

        private static IEnumerator ToShip()
        {
            for (var tries = 0; tries < 4 && Here.Alive && !Here.OnShip; tries++)
            {
                if (Here.Feet.y < -1f)
                {
                    yield return Moves.WalkStraight(Down[5], 0.6f, new Outcome(), 15);
                    yield return Moves.WalkStraight(Beside, 0.4f, new Outcome(), 10);
                    yield return Moves.WalkStraight(Foot, 0.4f, new Outcome(), 5);
                    var ladder = Eyes.Ladder(6);
                    if (ladder != null)
                    {
                        yield return Moves.Use(ladder, () => ladder.usingLadder, new Outcome(), 4);
                        yield return new WaitForSeconds(1);
                        yield return Moves.Climb(ladder, up: true);
                    }
                }
                foreach (var corner in Down.Take(3).Reverse())
                {
                    yield return Moves.WalkStraight(corner, 0.45f, new Outcome(), 6);
                }
            }
        }
    }
}
