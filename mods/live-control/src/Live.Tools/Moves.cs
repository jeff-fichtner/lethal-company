using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Live.Protocol;
using Live.Tools.Thinking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Object = UnityEngine.Object;

namespace Live.Tools
{
    /// <summary>How a move ended.</summary>
    internal sealed class Outcome
    {
        public bool Ok { get; private set; }

        public string Why { get; private set; } = "not finished";

        public void Done()
        {
            Ok = true;
            Why = "done";
        }

        public void Failed(string why)
        {
            Ok = false;
            Why = why;
        }
    }

    /// <summary>What the bot can do with its hands and feet. Each move runs over many frames and tells how it ended.</summary>
    internal static class Moves
    {
        private const float CornerReach = 0.45f;
        private const string Seen = "in sight and in reach";
        private const int ClimbTries = 3;

        // This near to a corner, and on stairs, the eyes stay ahead.
        private const float StraightOn = 0.9f;
        private const float Level = 1.2f;

        // Without coming a metre nearer in this time, the walk is given up.
        private const float Patience = 25f;

        // Around a thing that can't be got at, no longer than this.
        private const float GrabPatience = 14f;

        // From higher up one breaks something, or lands where nobody comes back from.
        private const float DeepFall = 5f;

        // The game lets the view go down no further than 60 degrees.
        private const float Steepest = 52f;

        private static readonly FieldInfo DoorIsOpen = typeof(DoorLock).GetField("isDoorOpened", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ToolException("The game has no isDoorOpened any more");

        /// <summary>How the feet get on, over all walks: one that is called off every few seconds is as stuck as one that isn't.</summary>
        private static readonly Footing Feet = new Footing();

        /// <summary>Walks ducked, which makes no sound.</summary>
        public static bool Quiet { get; set; }

        private static DoorLock[] _doors = new DoorLock[0];
        private static float _doorsRead = -100;

        /// <summary>Walks over the walkable map, around dangers, opening doors. Ends early when <paramref name="stop"/> gives a reason.</summary>
        /// <param name="onwards">Another walk follows: it keeps its pace at the end.</param>
        public static IEnumerator WalkTo(Vector3 goal, float within, Outcome end, Func<string?>? stop = null, bool onwards = false)
        {
            Paths.Route? route = null;
            var corner = 1;
            var planned = -100f;
            Feet.Begin(Threats.Numbers(Here.Feet), Time.time);
            var noWay = 0;
            var climbs = 0;
            var nearest = float.PositiveInfinity;
            var nearestAt = Time.time;
            var ducked = -100f;
            var duckUntil = -100f;
            var leapt = -100f;
            var pitAt = -100f;
            var steppedBack = -100f;
            var edgeAt = -100f;
            var edge = false;
            while (true)
            {
                if (!Here.Alive)
                {
                    Controls.Stand();
                    end.Failed("dead");
                    yield break;
                }
                var reason = stop?.Invoke();
                if (reason != null)
                {
                    if (!onwards)
                    {
                        Controls.Stand();
                    }
                    end.Failed(reason);
                    yield break;
                }
                var me = Here.Feet;
                if (Flat(me, goal) < within && Mathf.Abs(me.y - goal.y) < 2.5f)
                {
                    if (!onwards)
                    {
                        Controls.Stand();
                    }
                    end.Done();
                    yield break;
                }
                if (Here.Me.isClimbingLadder && Here.Me.currentTriggerInAnimationWith != null)
                {
                    // An order that ended halfway left the player on it.
                    yield return Climb(Here.Me.currentTriggerInAnimationWith, up: goal.y > me.y);
                    planned = -100;
                    continue;
                }
                if (route == null || Time.time > planned + 1.5f)
                {
                    planned = Time.time;
                    route = Paths.Best(me, goal);
                    corner = 1;
                    if (route == null)
                    {
                        Controls.Stand();
                        if (++noWay > 4)
                        {
                            end.Failed("no way there");
                            yield break;
                        }
                        // A door may have been unlocked just now.
                        WalkableMap.Forget();
                        yield return new WaitForSeconds(0.5f);
                        continue;
                    }
                    noWay = 0;
                    if (route.Length < nearest - 1 || route.Length > nearest + 20)
                    {
                        nearest = route.Length;
                        nearestAt = Time.time;
                    }
                    else if (Time.time > nearestAt + Patience)
                    {
                        Controls.Stand();
                        end.Failed($"no nearer than {nearest:0} m for {Patience:0} s");
                        yield break;
                    }
                }
                while (corner < route.Corners.Length - 1 && Flat(me, route.Corners[corner]) < CornerReach && Mathf.Abs(me.y - route.Corners[corner].y) < 2f)
                {
                    corner++;
                }
                var next = route.Corners[Mathf.Min(corner, route.Corners.Length - 1)];
                if (corner >= route.Corners.Length - 1 && Flat(me, next) < 0.2f && Flat(me, goal) >= within)
                {
                    // The walkable map ends short of the goal: this is as close as one can get.
                    Controls.Stand();
                    end.Failed($"the way ends {Vector3.Distance(me, goal):0.0} m short");
                    yield break;
                }
                var door = DoorAhead(me, next);
                if (door != null)
                {
                    yield return Work(door);
                    Feet.Again(Threats.Numbers(Here.Feet), Time.time);
                    planned = -100;
                    continue;
                }
                var ladder = LadderTowards(me, next);
                if (ladder != null)
                {
                    if (++climbs > ClimbTries)
                    {
                        Controls.Stand();
                        end.Failed($"couldn't climb the ladder at {string.Join(", ", StateTools.Round(ladder.transform.position))}");
                        yield break;
                    }
                    if (Here.Me.twoHanded && !WalkableMap.WithBothHandsFull(ladder))
                    {
                        yield return JumpUp(next);
                    }
                    else
                    {
                        yield return Climb(ladder, up: next.y > me.y);
                    }
                    if (Mathf.Abs(Here.Feet.y - me.y) > 1f)
                    {
                        climbs = 0;
                    }
                    Feet.Again(Threats.Numbers(Here.Feet), Time.time);
                    planned = -100;
                    continue;
                }
                var gap = GapAhead(me, next) && !(Fair.Eyes.Leads && Fair.Eyes.Goes(me, next, 1f));
                if (gap && Fair.Eyes.Leads && Time.time > steppedBack + 2 && Fair.Eyes.Footing(me) is Vector3 firm && Flat(firm, me) > 0.15f)
                {
                    // Over the edge by half a foot, the gap is beside the way and not in it: back onto the floor first.
                    steppedBack = Time.time;
                    yield return WalkStraight(firm, 0.1f, new Outcome(), 0.6f);
                    planned = -100;
                    continue;
                }
                if (Fair.Eyes.Leads && gap && Pit(me + ((next - me).normalized * 0.7f)))
                {
                    // A miss over a deep pit is the end: another way, or none.
                    Controls.Stand();
                    Fair.Eyes.Stopped(me, next);
                    planned = -100;
                    if (Time.time > pitAt + 0.5f)
                    {
                        pitAt = Time.time;
                        Feet.Trouble();
                    }
                    if (Feet.Stuck > 9)
                    {
                        Feet.GiveUp();
                        end.Failed("stuck before a pit in the way");
                        yield break;
                    }
                    yield return null;
                    continue;
                }
                if (gap && Fair.Eyes.Leads && OverAPit(me, me + ((next - me).normalized * 2.4f)))
                {
                    Fair.Eyes.Stopped(me, next);
                    planned = -100;
                    if (Time.time > pitAt + 0.5f)
                    {
                        pitAt = Time.time;
                        Feet.Trouble();
                    }
                }
                else if (gap)
                {
                    yield return Jump();
                }
                else if (Time.time > leapt + 3 && !(Fair.Eyes.Leads && PitAround(me)) && WalkableMap.All().Any(c => c.crossing.Barrier > 0.5f && !c.crossing.Ladder && c.crossing.Joins(Threats.Numbers(me), Threats.Numbers(next))))
                {
                    // Over a rail or onto a ledge, with the run up to it: close to the wall the jump falls short.
                    leapt = Time.time;
                    yield return JumpUp(next);
                    Feet.Again(Threats.Numbers(Here.Feet), Time.time);
                    planned = -100;
                    continue;
                }
                Controls.LookAhead();
                Controls.WalkTowards(next);
                Pace(Vector3.Distance(me, goal));
                if (Time.time > edgeAt + 0.15f)
                {
                    edgeAt = Time.time;
                    edge = Fair.Eyes.Leads && PitAround(me);
                }
                if (edge)
                {
                    // Running, one overshoots a corner by a step.
                    Controls.Sprint = false;
                }
                var low = Quiet || Time.time < duckUntil || LowAhead(me, next);
                if (Fair.Eyes.Open && !edge && Flat(me, next) > StraightOn && Feet.Stuck == 0 && Mathf.Abs(next.y - me.y) < Level)
                {
                    Controls.LookAbout();
                }
                if (low)
                {
                    // The game lets nobody duck who sprints.
                    Controls.Sprint = false;
                }
                if (Time.time > ducked + 0.4f && Here.Me.isCrouching != low && !Here.Me.isSprinting)
                {
                    ducked = Time.time;
                    Controls.Press(Key.LeftCtrl);
                }
                if (Feet.Fails(Threats.Numbers(Here.Feet), Time.time))
                {
                    var stuck = Feet.Stuck;
                    if (stuck % 4 == 0)
                    {
                        Fair.Eyes.Stopped(me, next);
                    }
                    var leaf = DoorAhead(me, next, open: true);
                    // A jump from below a walkway lands on it, so where the way doesn't lead up, ducking comes first.
                    var duck = stuck % 3 == (next.y > me.y + 0.3f ? 2 : 1);
                    if (stuck > 9)
                    {
                        Feet.GiveUp();
                        Controls.Stand();
                        end.Failed($"stuck at {StateTools.Round(Here.Feet)[0]}, {StateTools.Round(Here.Feet)[1]}, {StateTools.Round(Here.Feet)[2]}");
                        yield break;
                    }
                    if (stuck % 3 == 2 && leaf != null)
                    {
                        // In a narrow tunnel an open door can stand across the way.
                        yield return Work(leaf);
                    }
                    else if (Fair.Eyes.Leads && !duck && PitAround(Here.Feet))
                    {
                        // No jump and no step aside at the edge of a pit.
                        Fair.Eyes.Stopped(me, next);
                    }
                    else if (stuck % 3 == 0)
                    {
                        yield return StepAside(next, stuck % 2 == 0);
                    }
                    else if (duck)
                    {
                        // Between pipes and beams the way can be too low without anything ahead to see.
                        duckUntil = Time.time + 2.5f;
                    }
                    else
                    {
                        // Straight up it comes down where it was.
                        yield return JumpUp(next);
                        ducked = Time.time;
                    }
                    planned = -100;
                    Feet.Again(Threats.Numbers(Here.Feet), Time.time);
                }
                yield return null;
            }
        }

        /// <summary>Walks in a straight line, for places without a walkable map, such as the ship in orbit.</summary>
        public static IEnumerator WalkStraight(Vector3 goal, float within, Outcome end, float limit = 8)
        {
            var until = Time.time + limit;
            while (Flat(Here.Feet, goal) > within)
            {
                if (!Here.Alive || Time.time > until)
                {
                    Controls.Stand();
                    end.Failed(Here.Alive ? $"{Flat(Here.Feet, goal):0.0} m short" : "dead");
                    yield break;
                }
                Controls.LookAhead();
                Controls.WalkTowards(goal);
                yield return null;
            }
            Controls.Stand();
            end.Done();
        }

        /// <summary>Points the view at a thing in reach and waits until the view rests on it.</summary>
        public static IEnumerator Aim(Func<Collider?, bool> isIt, IEnumerable<Vector3> places, Outcome end)
        {
            foreach (var place in places)
            {
                var until = Time.time + 0.9f;
                Controls.LookAt(place);
                while (Time.time < until)
                {
                    if (Controls.OffTarget(place) < 2.5f && isIt(InView()))
                    {
                        end.Done();
                        yield break;
                    }
                    yield return null;
                }
            }
            end.Failed("it can't be reached from here");
        }

        /// <summary>Uses a trigger of the game (a door, a lever, a desk): looks at it, then presses or holds E until something happened.</summary>
        public static IEnumerator Use(InteractTrigger trigger, Func<bool> happened, Outcome end, float limit = 6)
        {
            var aim = new Outcome();
            yield return Aim(c => c != null && c.transform.GetComponent<InteractTrigger>() == trigger, PlacesOn(trigger.GetComponents<Collider>()), aim);
            if (!aim.Ok)
            {
                Controls.LookAhead();
                end.Failed(aim.Why);
                yield break;
            }
            var until = Time.time + limit;
            while (!happened() && Time.time < until && Here.Alive)
            {
                if (trigger.holdInteraction)
                {
                    Controls.Hold(Key.E, true);
                }
                else
                {
                    Controls.Press(Key.E);
                    yield return new WaitForSeconds(0.5f);
                }
                yield return null;
            }
            Controls.Hold(Key.E, false);
            Controls.LookAhead();
            if (happened())
            {
                end.Done();
            }
            else
            {
                end.Failed($"nothing happened ({trigger.hoverTip}{(trigger.interactable ? "" : $"; not usable: {trigger.disabledHoverTip}")})");
            }
        }

        /// <summary>Walks to an item and picks it up.</summary>
        public static IEnumerator Grab(GrabbableObject item, Outcome end, Func<string?>? stop = null)
        {
            if (!GameNetworkManager.Instance.gameHasStarted && !item.itemProperties.canBeGrabbedBeforeGameStart)
            {
                end.Failed("the game lets nobody pick it up before the session's first landing");
                yield break;
            }
            var floor = Paths.Floor(item.transform.position, 4f);
            var walk = new Outcome();
            var looked = -100f;
            if (floor != null)
            {
                yield return WalkTo(floor.Value, 1.1f, walk, () => stop?.Invoke() ?? (InReach() ? Seen : null));
            }
            else if (item.isInShipRoom && Here.Me.isInHangarShipRoom)
            {
                // The walkable map comes with a moon; in orbit there is none, and the ship's room is open enough to cross.
                yield return WalkStraight(item.transform.position, 1.1f, walk, 4);
            }
            else
            {
                end.Failed("it lies off the walkable map");
                yield break;
            }
            if (!walk.Ok && walk.Why != Seen && (walk.Why == "dead" || Vector3.Distance(Here.Me.gameplayCamera.transform.position, item.transform.position) > 3.2f))
            {
                end.Failed(walk.Why);
                yield break;
            }
            var late = Time.time + GrabPatience;
            var told = "";
            for (var attempt = 0; attempt < 4 && Time.time < late; attempt++)
            {
                if (!Here.Alive)
                {
                    end.Failed("dead");
                    yield break;
                }
                var aim = new Outcome();
                // Nobody looks straight down at their feet: what lies there is taken ducked, with the eyes further down.
                yield return Duck(Steepness(item) > Steepest);
                told = $"{told}; from {Vector3.Distance(Here.Me.gameplayCamera.transform.position, item.transform.position):0.0} m";
                yield return Aim(c => c != null && c.GetComponent<GrabbableObject>() == item, InSight(item.GetComponents<Collider>()).Concat(PlacesOn(item.GetComponents<Collider>())), aim);
                if (aim.Ok)
                {
                    Controls.Press(Key.E);
                    var until = Time.time + 1.6f;
                    while (Time.time < until && !(item.playerHeldBy == Here.Me && !Here.Me.isGrabbingObjectAnimation))
                    {
                        yield return null;
                    }
                    told = $"{told} pressed";
                    if (item.playerHeldBy == Here.Me)
                    {
                        Controls.LookAhead();
                        end.Done();
                        yield break;
                    }
                }
                // From another side: around the item, a step away.
                var angle = attempt * 100f;
                var side = item.transform.position + (Quaternion.Euler(0, angle, 0) * Vector3.forward * 1.3f);
                var spot = Paths.Floor(side, 1.5f);
                if (spot != null)
                {
                    yield return WalkTo(spot.Value, 0.4f, new Outcome(), () => stop?.Invoke() ?? (Time.time > late ? "takes too long" : null));
                }
                else if (Here.OnShip)
                {
                    yield return WalkStraight(side, 0.3f, new Outcome(), 1.5f);
                }
            }
            var covers = Covers(item);
            yield return Duck(false);
            Controls.LookAhead();
            end.Failed(covers == null ? $"it couldn't be picked up{told}, {InView()?.name ?? "nothing"} in view" : $"the {covers.itemProperties.itemName} lies in front of it: take that away first");

            // Under machines and shelves an item can be taken from further away than one gets to it.
            bool InReach()
            {
                if (Time.time < looked + 0.3f || !Here.Me.thisController.isGrounded || Vector3.Distance(Here.Me.gameplayCamera.transform.position, item.transform.position) > Here.Me.grabDistance)
                {
                    return false;
                }
                looked = Time.time;
                return InSight(item.GetComponents<Collider>()).Any();
            }
        }

        /// <summary>How far down one has to look at a thing, in degrees.</summary>
        private static float Steepness(GrabbableObject item)
        {
            var way = item.transform.position - Here.Me.gameplayCamera.transform.position;
            return Mathf.Atan2(-way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
        }

        private static IEnumerator Duck(bool down)
        {
            for (var tries = 0; tries < 3 && Here.Alive && Here.Me.isCrouching != down; tries++)
            {
                Controls.Sprint = false;
                Controls.Press(Key.LeftCtrl);
                yield return new WaitForSeconds(0.45f);
            }
        }

        /// <summary>The number the game gives its slot for a tool, which the mouse wheel doesn't reach.</summary>
        public const int ToolSlot = 50;

        public static void PressToolSlot()
        {
            var key = InputSystem.actions.FindAction("UseUtilitySlot", true).controls.OfType<KeyControl>().FirstOrDefault()
                ?? throw new ToolException("The game has no key for the tool's slot");
            Controls.Press(key.keyCode);
        }

        /// <summary>Puts down everything carried, one by one.</summary>
        public static IEnumerator DropAll(Outcome end)
        {
            var until = Time.time + 20;
            while (Here.Carried.Count > 0 && Time.time < until && Here.Alive)
            {
                var me = Here.Me;
                if (me.currentlyHeldObjectServer == null)
                {
                    if (me.ItemSlots.All(i => i == null))
                    {
                        PressToolSlot();
                    }
                    else
                    {
                        Controls.Scroll();
                    }
                    yield return new WaitForSeconds(0.4f);
                    continue;
                }
                var count = Here.Carried.Count;
                Controls.Press(Key.G);
                var wait = Time.time + 1f;
                while (Here.Carried.Count == count && Time.time < wait)
                {
                    yield return null;
                }
                yield return new WaitForSeconds(0.25f);
            }
            if (Here.Carried.Count == 0)
            {
                end.Done();
            }
            else
            {
                end.Failed($"still carries {Here.Carried.Count}");
            }
        }

        /// <summary>Goes through an entrance: walks to its door and holds E until it is on the other side.</summary>
        public static IEnumerator GoThrough(EntranceTeleport door, Outcome end, Func<string?>? stop = null)
        {
            var walk = new Outcome();
            yield return WalkTo(door.entrancePoint.position, 0.8f, walk, stop);
            if (!walk.Ok && Vector3.Distance(Here.Feet, door.transform.position) > 3.5f)
            {
                end.Failed(walk.Why);
                yield break;
            }
            var was = Here.Me.isInsideFactory;
            var trigger = door.GetComponent<InteractTrigger>();
            yield return Use(trigger, () => Here.Me.isInsideFactory != was, end, 8);
            if (end.Ok)
            {
                yield return new WaitForSeconds(0.4f);
            }
        }

        /// <summary>The ways through the building's doors on the bot's side, working ones only.</summary>
        public static List<EntranceTeleport> Doors()
        {
            return Object
                .FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None)
                .Where(e => e.isEntranceToBuilding != Here.Me.isInsideFactory && e.FindExitPoint())
                .OrderBy(e => e.entranceId)
                .ToList();
        }

        public static float Flat(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        /// <summary>Runs while there is breath for it, and walks to get it back.</summary>
        private static void Pace(float far)
        {
            var me = Here.Me;
            if (me.isExhausted || me.sprintMeter < 0.22f)
            {
                Controls.Sprint = false;
            }
            else if (me.sprintMeter > 0.55f && far > 3)
            {
                Controls.Sprint = true;
            }
        }

        /// <summary>Whether a fall from here is deeper than the legs bear.</summary>
        private static bool Pit(Vector3 at)
        {
            return !Physics.Raycast(at + (Vector3.up * 0.5f), Vector3.down, DeepFall + 0.5f, WalkableMap.Solid, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Whether a jump that goes a little wrong ends in a deep pit.</summary>
        public static bool OverAPit(Vector3 from, Vector3 to)
        {
            var side = Vector3.Cross(Vector3.up, to - from).normalized * 0.7f;
            return Enumerable.Range(0, 5)
                .Select(i => Vector3.Lerp(from, to, i / 4f) + (Vector3.up * 0.2f))
                .Any(p => Pit(p) || Pit(p + side) || Pit(p - side));
        }

        private static bool PitAround(Vector3 feet)
        {
            for (var turn = 0; turn < 360; turn += 30)
            {
                var ahead = Quaternion.Euler(0, turn, 0) * Vector3.forward;
                // Behind a wall there is nothing, and nobody falls into it.
                var chest = feet + (Vector3.up * 0.9f);
                var open = Physics.Raycast(chest, ahead, out var wall, 2.4f, WalkableMap.Solid & ~LayerMask.GetMask("Railing"), QueryTriggerInteraction.Ignore) ? wall.distance : 3f;
                foreach (var far in new[] { 0.8f, 1.6f, 2.4f })
                {
                    if (far < open && Pit(feet + (ahead * far)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Whether the ground ends right ahead on a way that goes on at the other side, not down.</summary>
        private static bool GapAhead(Vector3 me, Vector3 next)
        {
            var ahead = next - me;
            var below = -ahead.y;
            ahead.y = 0;
            if (!Here.Me.thisController.isGrounded || below > 1.5f || ahead.magnitude < 1f)
            {
                return false;
            }
            return !Physics.Raycast(me + (ahead.normalized * 0.6f) + (Vector3.up * 0.5f), Vector3.down, 2.5f, WalkableMap.Solid, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Whether one gets on only ducked: something hangs at the height of the head here or a step ahead.</summary>
        private static bool LowAhead(Vector3 me, Vector3 next)
        {
            var ahead = next - me;
            ahead.y = 0;
            if (ahead.sqrMagnitude < 0.01f)
            {
                return Here.Me.isCrouching;
            }
            // Somebody ducked is looked at a little behind too, not to rise into what is just passed.
            var from = Here.Me.isCrouching ? me - (ahead.normalized * 0.4f) : me;
            var far = Here.Me.isCrouching ? 1.3f : 0.9f;
            var standing = Physics.CapsuleCast(from + (Vector3.up * 0.8f), from + (Vector3.up * 2f), 0.35f, ahead, far, Here.Round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                || Physics.CheckCapsule(from + (Vector3.up * 0.8f), from + (Vector3.up * 2f), 0.35f, Here.Round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            return standing && !Physics.CapsuleCast(me + (Vector3.up * 0.8f), me + (Vector3.up * 1.1f), 0.35f, ahead, 0.9f, Here.Round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        private static IEnumerator StepAside(Vector3 next, bool right)
        {
            var ahead = next - Here.Feet;
            ahead.y = 0;
            var aside = Vector3.Cross(Vector3.up, ahead.normalized) * (right ? 1.5f : -1.5f);
            var place = Here.Feet + aside - (ahead.normalized * 0.7f);
            var until = Time.time + 0.6f;
            while (Time.time < until)
            {
                Controls.WalkTowards(place);
                yield return null;
            }
        }

        private static Collider? InView()
        {
            var camera = Here.Me.gameplayCamera.transform;
            return Physics.Raycast(new Ray(camera.position, camera.forward), out var hit, Here.Me.grabDistance, InteractableMask)
                ? hit.collider
                : null;
        }

        /// <summary>The layers the game's own reach looks at.</summary>
        private const int InteractableMask = 1073742656;

        /// <summary>The other item in reach that a look at this one meets first, if any.</summary>
        private static GrabbableObject? Covers(GrabbableObject item)
        {
            var eye = Here.Me.gameplayCamera.transform.position;
            return Physics.Raycast(eye, item.transform.position - eye, out var hit, Here.Me.grabDistance, InteractableMask)
                && hit.collider.TryGetComponent<GrabbableObject>(out var met) && met != item ? met : null;
        }

        /// <summary>The place on a thing that shows best where other things cover part of it, or none.</summary>
        private static IEnumerable<Vector3> InSight(IEnumerable<Collider> colliders)
        {
            const int Across = 6;
            var eye = Here.Me.gameplayCamera.transform.position;
            foreach (var collider in colliders.Where(c => c.enabled))
            {
                var box = collider.bounds;
                var seen = new List<Vector3>();
                for (var i = 0; i < Across * Across * Across; i++)
                {
                    var part = new Vector3(i % Across, i / Across % Across, i / (Across * Across)) / (Across - 1);
                    var place = box.min + Vector3.Scale(box.size, part);
                    if (Physics.Raycast(eye, place - eye, out var hit, Here.Me.grabDistance, InteractableMask) && hit.collider == collider)
                    {
                        seen.Add(hit.point);
                    }
                }
                if (seen.Count > 0)
                {
                    // The one amid the others: at an edge the look slips off.
                    yield return seen.OrderBy(p => seen.Sum(q => Vector3.Distance(p, q))).First();
                }
            }
        }

        private static IEnumerable<Vector3> PlacesOn(IEnumerable<Collider> colliders)
        {
            foreach (var collider in colliders.Where(c => c.enabled))
            {
                var box = collider.bounds;
                yield return box.center;
                yield return box.center + (Vector3.up * box.extents.y * 0.7f);
                yield return box.center - (Vector3.up * box.extents.y * 0.6f);
                yield return collider is MeshCollider mesh && !mesh.convex ? box.center : collider.ClosestPoint(Here.Me.gameplayCamera.transform.position);
            }
        }

        private static DoorLock? DoorAhead(Vector3 me, Vector3 next, bool open = false)
        {
            if (!Here.Me.isInsideFactory)
            {
                return null;
            }
            if (Time.time > _doorsRead + 5)
            {
                _doorsRead = Time.time;
                _doors = Object.FindObjectsByType<DoorLock>(FindObjectsSortMode.None);
            }
            var ahead = next - me;
            ahead.y = 0;
            var reach = Mathf.Min(ahead.magnitude, 1.9f);
            foreach (var door in _doors)
            {
                if (door == null || door.isLocked || (bool)DoorIsOpen.GetValue(door) != open)
                {
                    continue;
                }
                var center = Middle(door);
                if (Mathf.Abs(center.y - me.y - 1.2f) > 2f || Flat(center, me) > 2.6f)
                {
                    continue;
                }
                var along = Vector3.Dot(center - me, ahead.normalized);
                var beside = Flat(center, me + (ahead.normalized * along));
                if (along > 0 && along < reach + 0.5f && beside < 0.9f)
                {
                    return door;
                }
            }
            return null;
        }

        public static Vector3 Middle(DoorLock door)
        {
            var collider = door.doorTrigger.GetComponent<Collider>();
            return collider != null ? collider.bounds.center : door.transform.position;
        }

        /// <summary>Opens a door, or closes an open one.</summary>
        public static IEnumerator Work(DoorLock door)
        {
            Controls.Stand();
            var before = (bool)DoorIsOpen.GetValue(door);
            var worked = new Outcome();
            yield return Use(door.doorTrigger, () => (bool)DoorIsOpen.GetValue(door) != before, worked, 2.5f);
            if (!worked.Ok && door.doorTriggerB != null)
            {
                yield return Use(door.doorTriggerB, () => (bool)DoorIsOpen.GetValue(door) != before, worked, 2.5f);
            }
            yield return new WaitForSeconds(worked.Ok ? 0.35f : 0.1f);
        }

        /// <summary>The ladder to take when the way goes straight up or down beside one.</summary>
        private static InteractTrigger? LadderTowards(Vector3 me, Vector3 next)
        {
            // A lower step is jumped. The way can begin and end some two metres off the ladder's own ends.
            if (Mathf.Abs(next.y - me.y) < 1.2f || Flat(me, next) > Mathf.Abs(next.y - me.y) + 1.5f)
            {
                return null;
            }
            var up = next.y > me.y;
            if (!up && me.y - next.y < Crossing.SafeDrop)
            {
                // Stepping off is quicker than the ladder and doesn't hurt from here.
                return null;
            }
            return Object
                .FindObjectsByType<InteractTrigger>(FindObjectsSortMode.None)
                .Where(t => t.isLadder && t.interactable && t.bottomOfLadderPosition != null && t.topOfLadderPosition != null)
                .Where(t => Vector3.Distance(up ? t.bottomOfLadderPosition.position : t.topOfLadderPosition.position, me) < 3.5f)
                .Where(t => Mathf.Abs((up ? t.topOfLadderPosition : t.bottomOfLadderPosition).position.y - next.y) < 2.5f)
                .OrderBy(t => Vector3.Distance(t.transform.position, me))
                .FirstOrDefault();
        }

        /// <summary>Presses the jump key; the game takes it from somebody who stands only.</summary>
        private static IEnumerator Jump()
        {
            if (Here.Me.isCrouching)
            {
                Controls.Press(Key.LeftCtrl);
                yield return new WaitForSeconds(0.3f);
            }
            Controls.Press(Key.Space);
        }

        /// <summary>Jumps onto a ledge, or over an edge and down.</summary>
        private static IEnumerator JumpUp(Vector3 ledge)
        {
            Controls.LookAhead();
            Controls.WalkTowards(ledge);
            yield return new WaitForSeconds(0.1f);
            // On a way down another roof or pipe can lie between, from which the map leads back up: on over that too.
            var start = Here.Feet.y;
            var down = start - ledge.y > 3f;
            yield return Jump();
            var until = Time.time + (down ? 3.5f : 1.2f);
            while (Time.time < until && Flat(Here.Feet, ledge) > 0.3f && !(down && Here.Feet.y < start - 3f))
            {
                Controls.WalkTowards(ledge);
                yield return null;
            }
            Controls.Stand();
            yield return new WaitForSeconds(0.2f);
        }

        public static IEnumerator Climb(InteractTrigger ladder, bool up)
        {
            Controls.Stand();
            if (!Here.Me.isClimbingLadder)
            {
                if (!up && !Here.Me.isCrouching)
                {
                    // From above, a ladder begins under the edge, out of reach for somebody who stands.
                    Controls.Press(Key.LeftCtrl);
                    yield return new WaitForSeconds(0.6f);
                }
                if (up)
                {
                    // From further off, the edge above is in the way and the game refuses.
                    yield return WalkStraight(WalkableMap.InFrontOf(ladder, 0.8f), 0.3f, new Outcome(), 1.5f);
                }
                // Getting on takes a moment, and another E meanwhile lets go again.
                yield return Use(ladder, () => ladder.usingLadder, new Outcome(), 4);
                var gotOn = Time.time + 3;
                while (ladder.usingLadder && !Here.Me.isClimbingLadder && Time.time < gotOn)
                {
                    yield return null;
                }
                if (!Here.Me.isClimbingLadder)
                {
                    if (Here.Me.isCrouching)
                    {
                        Controls.Press(Key.LeftCtrl);
                    }
                    yield break;
                }
            }
            var until = Time.time + 15;
            var height = Here.Feet.y;
            var moved = Time.time;
            while (Here.Me.isClimbingLadder && Time.time < until)
            {
                Controls.Hold(up ? Key.W : Key.S, true);
                if (Mathf.Abs(Here.Feet.y - height) > 0.05f)
                {
                    height = Here.Feet.y;
                    moved = Time.time;
                }
                else if (Time.time > moved + 0.7f)
                {
                    // Some ladders end a little under the ground they stand on; the game holds on there until E lets go.
                    Controls.Press(Key.E);
                    moved = Time.time;
                }
                yield return null;
            }
            Controls.Hold(Key.W, false);
            Controls.Hold(Key.S, false);
            while (Here.Me.inSpecialInteractAnimation && Time.time < until)
            {
                yield return null;
            }
        }
    }
}
