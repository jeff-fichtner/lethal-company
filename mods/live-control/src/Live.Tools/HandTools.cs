using System;
using System.Collections;
using System.Linq;
using Live.Protocol;
using Live.Tools.Thinking;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Live.Tools
{
    /// <summary>What a player does with hands and doors, one act at a time, with the game's own keys.</summary>
    public static class HandTools
    {
        [LiveTool("grab", "Walks to an item on the player's side of the entrances and picks it up: the nearest one of that name.")]
        public static IEnumerator Grab([Arg("The item's name, or part of it, as surroundings gives it")] string name, [Arg("A place [x, y, z]: the one nearest to it is taken, instead of the one nearest to the player")] float[]? near = null)
        {
            _ = Controls.Body;
            if (near != null && near.Length != 3)
            {
                throw new ToolException("near is a place of three numbers: [x, y, z]");
            }
            var place = near == null ? Here.Feet : new Vector3(near[0], near[1], near[2]);
            var item = Object
                .FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None)
                .Where(i => !i.isHeld && !i.deactivated && i.grabbable && i.itemProperties.itemName.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(i => Mathf.Abs(i.transform.position.y - Here.Feet.y) < 80)
                .OrderBy(i => Vector3.Distance(i.transform.position, place))
                .FirstOrDefault() ?? throw new ToolException($"No {name} lies on this side of the entrances");
            var end = new Outcome();
            yield return Moves.Grab(item, end);
            yield return Told(end, $"{item.itemProperties.itemName} ({item.scrapValue})");
        }

        [LiveTool("go_through", "Walks to an entrance and goes through it, in or out.")]
        public static IEnumerator GoThrough([Arg("0 is the main entrance, the others are fire exits")] int entrance = 0)
        {
            _ = Controls.Body;
            var doors = Moves.Doors();
            var door = doors.FirstOrDefault(d => d.entranceId == entrance)
                ?? throw new ToolException($"There is no entrance {entrance} here; there are {string.Join(", ", doors.Select(d => d.entranceId))}");
            var end = new Outcome();
            yield return Moves.GoThrough(door, end);
            yield return Told(end, $"entrance {entrance}");
        }

        [LiveTool("press", "Presses or holds a key of the game's keyboard: Space jumps, LeftCtrl crouches, G drops, R reloads, B builds.")]
        public static IEnumerator Press([Arg("The key's name")] string key, [Arg("How long to hold it; 0 is a tap")] float seconds = 0)
        {
            if (!Enum.TryParse<Key>(KeyNames.Of(key), true, out var known) || !Enum.IsDefined(typeof(Key), known) || known == Key.None)
            {
                throw new ToolException($"There is no key {key}: letters are A to Z, digits 0 to 9, others Space, LeftShift, LeftCtrl, Tab, Escape");
            }
            CheckSeconds(seconds);
            _ = Controls.Body;
            if (seconds <= 0)
            {
                Controls.Press(known);
                yield return new WaitForSeconds(0.3f);
            }
            else
            {
                Controls.Hold(known, true);
                yield return new WaitForSeconds(seconds);
                Controls.Hold(known, false);
                yield return null;
            }
            yield return new Answer(new { pressed = known.ToString(), seconds, at = StateTools.Round(Here.Feet) });
        }

        [LiveTool("hold_item", "Takes a carried item into the hand, by turning the mouse wheel to its slot, or with the key of the slot for a tool.")]
        public static IEnumerator HoldItem([Arg("The item's name, or part of it")] string name)
        {
            _ = Controls.Body;
            var me = Here.Me;
            var slot = Array.FindIndex(me.ItemSlots, Named);
            if (slot < 0 && Named(me.ItemOnlySlot))
            {
                slot = Moves.ToolSlot;
            }
            if (slot < 0)
            {
                throw new ToolException($"The player carries no {name}");
            }
            var end = new Outcome();
            for (var step = 0; me.currentItemSlot != slot && step < me.ItemSlots.Length * 2; step++)
            {
                if (slot == Moves.ToolSlot)
                {
                    Moves.PressToolSlot();
                }
                else
                {
                    Controls.Scroll();
                }
                yield return new WaitForSeconds(0.4f);
            }
            if (me.currentItemSlot == slot)
            {
                end.Done();
            }
            else
            {
                end.Failed("it didn't come into the hand: both hands are full, or the player is busy");
            }
            yield return Told(end, me.currentlyHeldObjectServer != null ? me.currentlyHeldObjectServer.itemProperties.itemName : "nothing");

            bool Named(GrabbableObject? item)
            {
                return item != null && item.itemProperties.itemName.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        [LiveTool("use_item", "Uses the item in the hand with the left mouse button: a flashlight, a shovel, a spray can.")]
        public static IEnumerator UseItem([Arg("How long to hold the button; 0 is a click")] float seconds = 0)
        {
            CheckSeconds(seconds);
            var item = Here.Me.currentlyHeldObjectServer ?? throw new ToolException("Nothing is in the hand");
            _ = Controls.Body;
            if (seconds <= 0)
            {
                Controls.Click();
                yield return new WaitForSeconds(0.5f);
            }
            else
            {
                Controls.HoldButton(true);
                yield return new WaitForSeconds(seconds);
                Controls.HoldButton(false);
                yield return null;
            }
            yield return new Answer(new { used = item != null ? item.itemProperties.itemName : "an item that is used up", battery = item != null && item.itemProperties.requiresBattery ? item.insertedBattery.charge : (float?)null });
        }

        private static void CheckSeconds(float seconds)
        {
            if (!(seconds >= 0 && seconds <= 30))
            {
                throw new ToolException("seconds is 0 to 30");
            }
        }

        private static Answer Told(Outcome end, string what)
        {
            return new Answer(new { end.Ok, end.Why, what, at = StateTools.Round(Here.Feet), carries = Here.Carried.Select(i => i.itemProperties.itemName) });
        }
    }
}
