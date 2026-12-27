using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Live.Tools.Thinking;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Live.Tools.Fair
{
    /// <summary>
    /// Plays a day fairly: decides from <see cref="Eyes.Known"/> alone and acts with the game's own keys. It meets the
    /// game's objects only by the number of a thing it knows.
    /// </summary>
    internal static class Player
    {
        private const float GlanceAgain = 7f;
        private const int Glances = 4;
        private const float AfterAnAlarm = 40f;
        private const int Alarms = 3;

        private static readonly List<string> Log = new List<string>();
        private static float _glanced;
        private static int _glances;
        private static int _alarms;
        private static float _checked;
        private static string? _reason;

        public static bool Busy { get; private set; }

        public static IReadOnlyList<string> Told => Log;

        /// <summary>When it means to be aboard, as a part of the day.</summary>
        public static float Aboard { get; private set; } = 0.62f;

        /// <summary>Rounds between the ship and the building until the day is over, then waits aboard.</summary>
        public static IEnumerator Day(float aboard, int entrance)
        {
            if (Busy)
            {
                throw new Protocol.ToolException("A fair day is already on");
            }
            Busy = true;
            Aboard = aboard;
            Log.Clear();
            _glances = 0;
            _alarms = 0;
            Eyes.Begin();
            if (Here.Me.isInsideFactory)
            {
                yield return Indoors(Here.Round.currentLevel.planetHasTime ? 150 : 0);
                yield return ToTheShip();
            }
            var round = 0;
            var emptyRounds = 0;
            while (Here.Alive && Here.Landed)
            {
                var doors = Moves.Doors();
                var walk = Vector3.Distance(Here.Feet, doors[0].entrancePoint.position) * 1.4f;
                if (Here.DayPart + (2.6f * walk * DayPerMetre) > Aboard || Here.Me.health < 40 || _alarms > Alarms || emptyRounds > 1)
                {
                    Tell($"stays aboard: {Here.Me.health} health, {_alarms} alarms");
                    break;
                }
                // The other door for another round, where the first is worked out or watched.
                var door = doors.FirstOrDefault(d => d.entranceId == entrance) ?? doors[0];
                var went = new Outcome();
                yield return Outside(() => Moves.GoThrough(door, went, Outdoors), went);
                Tell($"round {++round}: through entrance {door.entranceId}: {went.Ok} {went.Why}");
                if (went.Ok)
                {
                    Eyes.CameThrough(door.entranceId);
                    yield return new WaitForSeconds(1f);
                    yield return Indoors(Vector3.Distance(door.entrancePoint.position, Here.Round.middleOfShipNode.position) * 1.3f);
                }
                if (!Here.Alive)
                {
                    break;
                }
                emptyRounds = Here.Carried.Any(i => i.itemProperties.isScrap) ? 0 : emptyRounds + 1;
                yield return ToTheShip();
                entrance = emptyRounds > 0 && doors.Count > 1 ? doors.First(d => d.entranceId != entrance).entranceId : entrance;
            }
            Tell(Here.Me.isPlayerDead ? $"died: {Here.Me.causeOfDeath}" : "the day's work is done");
            Moves.Quiet = false;
            Controls.LetGo();
            Eyes.End();
            Busy = false;
        }

        private static float DayPerSecond => Here.Clock.globalTimeSpeedMultiplier * Here.Round.currentLevel.DaySpeedMultiplier / Here.Clock.totalTime;

        private static float DayPerMetre => DayPerSecond / 3.6f;

        private static IEnumerator Indoors(float toShip)
        {
            var last = "";
            while (Here.Alive && Here.Me.isInsideFactory && Here.Landed)
            {
                var act = Explorer.Next(Eyes.Known, How(toShip));
                if (act.Deed == Deed.Glance && Time.time < _glanced + GlanceAgain)
                {
                    act = _glances > Glances ? Explorer.Next(Eyes.Known, How(-99999)) : act;
                }
                if (act.ToString() != last)
                {
                    last = act.ToString();
                    Tell(last);
                }
                yield return Do(act, toShip);
                yield return null;
            }
        }

        private static IEnumerator Do(Act act, float toShip)
        {
            var end = new Outcome();
            _reason = null;
            var known = Eyes.Known;
            switch (act.Deed)
            {
                case Deed.Take:
                    var piece = Eyes.Piece(act.Thing!.Id);
                    if (piece != null)
                    {
                        yield return Moves.Grab(piece, end, () => Interrupted(toShip));
                    }
                    if (end.Ok)
                    {
                        known.Forget(act.Thing.Id);
                        Tell($"took {piece!.itemProperties.itemName} ({piece.scrapValue})");
                    }
                    else if (_reason == null)
                    {
                        known.GiveUp(act.Thing.Id);
                        Tell($"left {act.Thing.Name}: {end.Why}");
                    }
                    break;
                case Deed.Explore:
                    var goal = Eyes.Of(act.Place!.Value);
                    // Seen into from afar, an opening needs no visit.
                    var opens = Time.time + 0.5f;
                    var seenInto = false;
                    yield return Moves.WalkTo(goal, 0.9f, end, () =>
                    {
                        if (Time.time > opens)
                        {
                            opens = Time.time + 0.4f;
                            seenInto = !known.Ground.Opens(act.Place.Value);
                        }
                        return Interrupted(toShip) ?? (seenInto ? "seen into" : null);
                    });
                    if (_reason == null && !seenInto)
                    {
                        // Ticked off before the look: what the look adds is new.
                        known.Ground.Explored(act.Place.Value);
                        yield return LookAround();
                    }
                    break;
                case Deed.OpenDoor:
                    var door = Eyes.Door(act.Thing!.Id);
                    if (door == null)
                    {
                        known.Forget(act.Thing.Id);
                        break;
                    }
                    yield return Moves.WalkTo(Eyes.Of(act.Place!.Value), 1.5f, end, () => Interrupted(toShip));
                    if (_reason != null)
                    {
                        break;
                    }
                    yield return Moves.Work(door);
                    known.GiveUp(act.Thing.Id);
                    known.Ground.Changed();
                    yield return LookAround();
                    break;
                case Deed.Ride:
                    yield return Ride(act, end);
                    Tell($"rode the elevator: {end.Ok} {end.Why}");
                    break;
                case Deed.GoOut:
                    if (act.Why.Contains(" away, doing"))
                    {
                        _alarms++;
                    }
                    var exit = Moves.Doors().FirstOrDefault(d => d.entranceId == act.Thing!.Id - 1);
                    if (exit == null)
                    {
                        known.Forget(act.Thing!.Id);
                        break;
                    }
                    yield return Moves.GoThrough(exit, end, () => Eyes.Known.Of(Sort.Monster).Any(m => m.Name == "Spring" && !m.Heard && m.At > Time.time - 0.5f && Vector3.Distance(Eyes.Of(m.Place), Here.Feet) < 12) ? "it is watched" : null);
                    if (!end.Ok)
                    {
                        Tell($"not out: {end.Why}");
                    }
                    break;
                case Deed.Hide:
                    yield return Moves.WalkTo(Eyes.Of(act.Place!.Value), 1f, end, Every(3f));
                    break;
                case Deed.Glance:
                    _glanced = Time.time;
                    _glances++;
                    Controls.Stand();
                    Controls.LookAt(Eyes.Of(act.Thing!.Place));
                    yield return new WaitForSeconds(0.7f);
                    Controls.LookAhead();
                    break;
                case Deed.Stare:
                    yield return BackAway(act.Thing!);
                    break;
                default:
                    Controls.Stand();
                    yield return new WaitForSeconds(act.Deed == Deed.Freeze ? 0.6f : 2f);
                    if (act.Deed == Deed.StandStill)
                    {
                        known.Ground.LookAgain();
                        yield return LookAround();
                    }
                    break;
            }
        }

        /// <summary>Walks backwards along the way out with the eyes on a monster that moves only unseen.</summary>
        private static IEnumerator BackAway(Thing monster)
        {
            var until = Time.time + 6;
            while (Here.Alive && Time.time < until)
            {
                var seen = Eyes.Known.Find(monster.Id);
                if (seen == null || seen.At < Time.time - 0.6f)
                {
                    break;
                }
                var exit = Eyes.Known.Of(Sort.Exit).OrderBy(e => System.Numerics.Vector3.Distance(e.Place, Eyes.Of(Here.Feet))).FirstOrDefault();
                var way = exit == null ? null : Eyes.Way(Here.Feet, Eyes.Of(exit.Place));
                Controls.Sprint = false;
                Controls.LookAt(Eyes.Of(seen.Place) + Vector3.up);
                if (way != null && way.Length > 1)
                {
                    var next = way.FirstOrDefault(c => Moves.Flat(c, Here.Feet) > 0.6f);
                    Controls.WalkTowards(next == default ? way[way.Length - 1] : next);
                    if (exit != null && Vector3.Distance(Eyes.Of(exit.Place), Here.Feet) < 2.5f)
                    {
                        break;
                    }
                }
                yield return new WaitForSeconds(0.2f);
            }
            Controls.Stand();
            Controls.LookAhead();
        }

        private static IEnumerator Ride(Act act, Outcome end)
        {
            var lift = RoundManager.Instance.currentMineshaftElevator;
            var down = lift.elevatorMovingDown;
            var walk = new Outcome();
            yield return Moves.WalkTo(Eyes.Of(act.Place!.Value), 2.2f, walk);
            yield return Moves.WalkStraight(lift.elevatorInsidePoint.position, 0.5f, walk, 5);
            var button = lift.GetComponentsInChildren<InteractTrigger>().OrderBy(t => Vector3.Distance(t.transform.position, Here.Feet)).FirstOrDefault();
            if (button == null)
            {
                end.Failed("no button in reach");
                yield break;
            }
            yield return Moves.Use(button, () => lift.elevatorMovingDown != down || !lift.elevatorFinishedMoving, end, 5);
            var until = Time.time + 40;
            yield return new WaitForSeconds(1f);
            while (Here.Alive && Time.time < until && !lift.elevatorFinishedMoving)
            {
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);
            if (end.Ok && !lift.elevatorMovingDown)
            {
                Eyes.Known.GiveUp(act.Thing!.Id);
            }
            yield return LookAround();
        }

        private static IEnumerator LookAround()
        {
            Controls.Stand();
            var yaw = Here.Me.thisPlayerBody.eulerAngles.y;
            // Down as well as ahead: stairs lead on below the view.
            foreach (var (turn, down) in new[] { (0f, 45f), (80f, 15f), (150f, 40f), (220f, 15f), (290f, 40f) })
            {
                var eye = Here.Me.gameplayCamera.transform.position;
                Controls.LookAt(eye + (Quaternion.Euler(down, yaw + turn, 0) * Vector3.forward * 5));
                yield return new WaitForSeconds(0.32f);
                if (!Here.Alive || Explorer.Alarm(Eyes.Known, How(0)) != null)
                {
                    break;
                }
            }
            Controls.LookAhead();
        }

        private static IEnumerator ToTheShip()
        {
            var end = new Outcome();
            var bag = Here.Round.middleOfShipNode.position;
            for (var tries = 0; tries < 6 && Here.Alive && !Here.OnShip; tries++)
            {
                yield return Outside(() => Moves.WalkTo(bag, 1.2f, end, Outdoors), end);
            }
            if (Here.OnShip)
            {
                yield return Moves.DropAll(end);
                Tell($"aboard at {Here.ClockText()}, the ship holds {Here.Stored.Sum(i => i.scrapValue)}");
            }
            else
            {
                Tell($"not aboard: {end.Why}");
            }
        }

        /// <summary>A stretch outside, ducked where something blind is about.</summary>
        private static IEnumerator Outside(Func<IEnumerator> stretch, Outcome end)
        {
            for (var tries = 0; tries < 5 && Here.Alive && !end.Ok; tries++)
            {
                yield return stretch();
                if (_reason != null)
                {
                    Tell(_reason);
                    _reason = null;
                }
            }
            Moves.Quiet = false;
        }

        private static string? Outdoors()
        {
            if (Time.time > _checked + 0.3f)
            {
                _checked = Time.time;
                var dogs = Eyes.Known.Of(Sort.Monster).Where(m => m.At > Time.time - 8 && Nature.Of(m.Name, m.Doing).answer == Response.Hush);
                Moves.Quiet = dogs.Any(d => Vector3.Distance(Eyes.Of(d.Place), Here.Feet) < 28);
            }
            return null;
        }

        /// <summary>Why the errand under way ends: a danger, or a better thing to do.</summary>
        private static string? Interrupted(float toShip)
        {
            if (Time.time < _checked + 0.25f)
            {
                return _reason;
            }
            _checked = Time.time;
            var alarm = Explorer.Alarm(Eyes.Known, How(toShip));
            if (alarm != null && !(alarm.Deed == Deed.Glance && Time.time < _glanced + GlanceAgain))
            {
                _reason = alarm.ToString();
            }
            return _reason;
        }

        private static Func<string?> Every(float seconds)
        {
            var until = Time.time + seconds;
            return () => Time.time > until ? "looks again" : null;
        }

        private static Self How(float toShip)
        {
            var me = Here.Me;
            return new Self
            {
                Place = Eyes.Of(Here.Feet),
                Inside = me.isInsideFactory,
                Health = me.health,
                FreeSlots = Here.FreeSlots,
                BothHands = me.twoHanded,
                Weight = me.carryWeight,
                Carried = Here.Carried.Count,
                DayPart = Here.DayPart,
                DayPerMetre = DayPerMetre,
                DoorToShip = toShip,
                Aboard = Aboard,
                Now = Time.time,
            };
        }

        private static void Tell(string what)
        {
            Log.Add($"{Here.ClockText()} {what}");
        }
    }
}
