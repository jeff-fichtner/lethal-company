using System;
using System.Collections;
using System.Linq;
using Live.Tools.Thinking;
using UnityEngine;

namespace Live.Tools.Fair
{
    /// <summary>What the fair player does with what it carries: light, a weapon, scrap put down or sold.</summary>
    internal static class Hands
    {
        // Below this the lamp is charged when the charger is at hand.
        private const float Full = 0.95f;

        public static FlashlightItem? Lamp => Here.Carried.OfType<FlashlightItem>().Where(f => f.flashlightTypeID < 2).OrderByDescending(f => f.insertedBattery.charge).FirstOrDefault();

        /// <summary>Takes one carried thing into the hand.</summary>
        public static IEnumerator Take(GrabbableObject item)
        {
            var me = Here.Me;
            for (var tries = 0; tries < 10 && Here.Alive && me.currentlyHeldObjectServer != item; tries++)
            {
                if (item == me.ItemOnlySlot)
                {
                    Moves.PressToolSlot();
                }
                else if (Array.IndexOf(me.ItemSlots, item) < 0)
                {
                    yield break;
                }
                else
                {
                    Controls.Scroll();
                }
                yield return new WaitForSeconds(0.35f);
            }
        }

        /// <summary>Switches the lamp on or off. It goes on shining from the belt.</summary>
        public static IEnumerator Light(bool on)
        {
            var lamp = Lamp;
            if (lamp == null || lamp.isBeingUsed == on || (on && (lamp.insertedBattery.empty || Here.Me.twoHanded)))
            {
                yield break;
            }
            yield return Take(lamp);
            for (var tries = 0; tries < 3 && Here.Alive && Here.Me.currentlyHeldObjectServer == lamp && lamp.isBeingUsed != on; tries++)
            {
                Controls.Click();
                yield return new WaitForSeconds(0.4f);
            }
        }

        /// <summary>Aboard: fills the lamp at the charger.</summary>
        public static IEnumerator Charge(Outcome end)
        {
            var lamp = Lamp;
            if (lamp == null || lamp.insertedBattery.charge > Full)
            {
                end.Done();
                yield break;
            }
            yield return Take(lamp);
            var charger = Eyes.Fixture<ItemCharger>();
            if (charger == null)
            {
                end.Failed("no charger aboard");
                yield break;
            }
            var trigger = charger.triggerScript;
            var stand = trigger.transform.position + ((Here.Round.middleOfShipNode.position - trigger.transform.position).normalized * 1.4f);
            yield return Moves.WalkStraight(new Vector3(stand.x, Here.Feet.y, stand.z), 0.5f, new Outcome(), 5);
            yield return new WaitForSeconds(1.1f);
            yield return Moves.Use(trigger, () => lamp.insertedBattery.charge > Full, end, 5);
        }

        /// <summary>Aboard: opens or shuts the ship's door, by the buttons beside it. Shut, it keeps everything out for as long as its power lasts.</summary>
        public static IEnumerator ShipDoor(bool open)
        {
            if (!Here.OnShip || Here.Round.hangarDoorsClosed != open)
            {
                yield break;
            }
            var button = Eyes.Trigger(open ? "Open door" : "Close door", 25);
            if (button == null)
            {
                yield break;
            }
            // It hangs beside the door's inner side. The suits stand along the same wall, so the way is down the middle of the ship.
            var at = button.transform.position;
            var middle = Here.Round.middleOfShipNode.position.z;
            yield return Moves.WalkStraight(new Vector3(Here.Feet.x, Here.Feet.y, middle), 0.5f, new Outcome(), 2);
            yield return Moves.WalkStraight(new Vector3(at.x + 1.2f, Here.Feet.y, middle), 0.5f, new Outcome(), 4);
            yield return Moves.WalkStraight(new Vector3(at.x + 1.2f, Here.Feet.y, at.z + 1), 0.4f, new Outcome(), 2);
            yield return Moves.Use(button, () => Here.Round.hangarDoorsClosed != open, new Outcome(), 4);
        }

        private static Vector3 FreeSpot()
        {
            var middle = Here.Round.middleOfShipNode.position;
            var lying = Here.Stored;
            return Enumerable.Range(0, 24)
                .Select(i => middle + new Vector3(((i % 8) - 4) * 1.1f, 0, ((i / 8) - 1) * 1.1f))
                .OrderByDescending(p => Mathf.Min(1.1f, lying.Select(l => Moves.Flat(l.transform.position, p)).DefaultIfEmpty(9).Min()))
                .ThenBy(p => Moves.Flat(p, Here.Feet))
                .First();
        }

        /// <summary>Puts down the scrap, one piece after the other, and keeps the tools.</summary>
        public static IEnumerator DropScrap(Outcome end)
        {
            var until = Time.time + 25;
            // With a piece for both hands nobody gets at the other slots: what is in the hands goes down first.
            while (Here.Alive && Time.time < until && Here.Carried.Where(i => i.itemProperties.isScrap).OrderByDescending(i => i == Here.Me.currentlyHeldObjectServer).FirstOrDefault() is GrabbableObject piece)
            {
                // Side by side: in a heap the upper pieces keep one from taking the lower ones.
                yield return Moves.WalkStraight(FreeSpot(), 0.3f, new Outcome(), 2.5f);
                yield return Take(piece);
                if (Here.Me.currentlyHeldObjectServer != piece)
                {
                    break;
                }
                Controls.Press(UnityEngine.InputSystem.Key.G);
                var wait = Time.time + 1f;
                while (piece.playerHeldBy == Here.Me && Time.time < wait)
                {
                    yield return null;
                }
                yield return new WaitForSeconds(0.25f);
            }
            var left = Here.Carried.Count(i => i.itemProperties.isScrap);
            if (left == 0)
            {
                end.Done();
            }
            else
            {
                end.Failed($"still carries {left}");
            }
        }
    }
}
