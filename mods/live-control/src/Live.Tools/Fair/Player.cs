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
        private const float BreathOutside = 12f;

        // What creeps half a metre a second is out of the way after this, and the way to the ship and back takes four times as long.
        private const float SlowBreath = 25f;
        private const int Waits = 2;

        // As many ends of seen floor in one direction are worth a stop for a look.
        private const int Worth = 6;

        // Fewer places than this to get to: one stands on something.
        private const int Cramped = 40;

        // Aboard this near to the end of the day, it stays there: the ship's door is shut behind it.
        private const float LastTrip = 0.12f;

        // Metres a second, ladders and doors on the way included.
        private const float SlowestWalk = 1.8f;

        // The way between ship and building as often as it has to fit into the rest of the day for an opened gate to be worth it.
        private const float GateTrip = 2.6f;

        // Seconds in one place without a reason to wait there.
        private const float Patience = 20;

        // Steps it takes onto floor no look has shown, at one opening.
        private const int Gropes = 3;

        // As long after it knew of no way on, it feels for one with its feet at every opening, not on stairs alone.
        private const float Lost = 40;

        private static readonly List<string> Log = new List<string>();
        private static Standstill _still = new Standstill(Patience);

        // When it last knew of no way on.
        private static float _lostAt = float.NegativeInfinity;
        private static readonly System.Random Dice = new System.Random();
        private static float _glanced;
        private static int _glances;
        private static int _alarms;

        // The door it came out by is watched, or there is nothing left behind it.
        private static bool _watched;

        // Everything it could get to from that door has been looked at.
        private static bool _workedOut;

        // The shut gates it has told of.
        private static readonly HashSet<int> _gates = new HashSet<int>();

        // The building's power is off.
        private static bool _powerless;

        // A monster drove it out of the building.
        private static bool _fled;

        // Something slow stands near the way in, and how often it has waited for it to go.
        private static bool _slowOne;
        private static int _waits;
        private static float _stung = -100;
        private static int _health;
        private static float _checked;
        private static List<GrabbableObject> _carried = new List<GrabbableObject>();

        // What each piece taken today counts for.
        private static readonly Dictionary<int, int> Worths = new Dictionary<int, int>();

        // A piece lying this far from where it was seen was moved, in metres.
        private const float Stray = 1.5f;

        private static float _held;
        private static Vector3 _ground;
        private static string? _reason;
        private static Vector3? _goal;
        private static float _cutChecked;

        public static bool Busy { get; private set; }

        public static IReadOnlyList<string> Told => Log;

        /// <summary>When it means to be aboard, as a part of the day.</summary>
        public static float Aboard { get; private set; }

        /// <summary>An error ended the last work before its end.</summary>
        public static bool Broke { get; private set; }

        /// <summary>Sets the player to a day's work or to selling; fails when it is at work already.</summary>
        public static void Start(IEnumerator work)
        {
            if (Busy)
            {
                throw new Protocol.ToolException("The fair player is at work already");
            }
            Busy = true;
            Broke = false;
            Log.Clear();
            Controls.Body.StartCoroutine(ToTheEnd(work));
        }

        /// <summary>Steps through the work and all it calls. Unity drops the whole chain at an error and tells nobody.</summary>
        private static IEnumerator ToTheEnd(IEnumerator work)
        {
            var chain = new Stack<IEnumerator>();
            chain.Push(work);
            while (chain.Count > 0)
            {
                bool more;
                try
                {
                    more = chain.Peek().MoveNext();
                }
                catch (Exception e)
                {
                    Broke = true;
                    Tell($"an error ends the work: {e.Message}");
                    Debug.LogError($"The fair player's work broke: {e}");
                    break;
                }
                if (!more)
                {
                    chain.Pop();
                }
                else if (chain.Peek().Current is IEnumerator inner)
                {
                    chain.Push(inner);
                }
                else
                {
                    yield return chain.Peek().Current;
                }
            }
            Moves.Quiet = false;
            Controls.LetGo();
            Eyes.End();
            Busy = false;
        }

        /// <summary>Rounds between the ship and the building until the day is over, then waits aboard.</summary>
        /// <param name="enough">What the day has to bring: once that is aboard, no risk is taken for more.</param>
        public static IEnumerator Day(float aboard, int entrance, bool fetch, int enough)
        {
            Aboard = aboard;
            _glances = 0;
            _alarms = 0;
            _still = new Standstill(Patience);
            _workedOut = false;
            _fled = false;
            _slowOne = false;
            _waits = 0;
            _powerless = false;
            _gates.Clear();
            _carried.Clear();
            Worths.Clear();
            _health = Here.Me.health;
            Eyes.Begin();
            if (Here.Me.isInsideFactory)
            {
                yield return Indoors(Here.Round.currentLevel.planetHasTime ? 150 : 0);
                yield return ToTheShip();
            }
            if (Here.OnShip)
            {
                yield return Errands.Equip(Tell);
                yield return Hands.Charge(new Outcome());
            }
            if (fetch)
            {
                yield return Errands.Fetch(Tell, () => Outdoors() ?? (Time.time < _stung + 5 ? "bees" : null));
                if (Time.time < _stung + 10)
                {
                    yield return ToTheShip();
                }
            }
            var round = 0;
            var emptyRounds = 0;
            var opened = false;
            var before = Here.Stored.Sum(i => i.scrapValue);
            while (Here.Alive && Here.Landed)
            {
                var brought = Here.Stored.Sum(i => i.scrapValue) - before;
                if (Here.OnShip && brought >= enough)
                {
                    Tell($"stays aboard: {brought} brought today is enough");
                    break;
                }
                var doors = Eyes.Entrances();
                var home = Vector3.Distance(Here.Round.middleOfShipNode.position, doors[0].entrancePoint.position);
                // For a gate just opened there is only the way there, the way back and a while behind it.
                var walk = opened ? GateTrip * home : (Vector3.Distance(Here.Feet, doors[0].entrancePoint.position) + (1.6f * home)) * 1.4f;
                opened = false;
                if (Here.DayPart + (walk * DayPerMetre) > Aboard || Here.Me.health < Explorer.Hurt || _alarms > Alarms || emptyRounds > 3)
                {
                    Tell($"stays aboard: {Here.Me.health} health, {_alarms} alarms");
                    yield return ToTheShip();
                    break;
                }
                // The other door for another round, where the first is worked out or watched.
                var door = doors.FirstOrDefault(d => d.entranceId == entrance) ?? doors[0];
                var went = new Outcome();
                yield return Hands.ShipDoor(open: true);
                yield return Outside(() => Moves.GoThrough(door, went, Outdoors), went);
                Tell($"round {++round}: through entrance {door.entranceId}: {went.Ok} {went.Why}");
                if (went.Ok)
                {
                    Eyes.CameThrough(door.entranceId);
                    yield return new WaitForSeconds(0.6f);
                    yield return Hands.Light(true);
                    yield return Indoors(Vector3.Distance(door.entrancePoint.position, Here.Round.middleOfShipNode.position) * 1.3f);
                }
                if (!Here.Alive)
                {
                    break;
                }
                if (_fled && !Here.Me.isInsideFactory && !Here.Me.twoHanded && How(0).Load < Explorer.GoodLoad && _alarms <= Alarms)
                {
                    // Most of what lives in there doesn't follow, and has gone elsewhere or let go a moment later.
                    _fled = false;
                    Tell("waits outside the door for a moment");
                    Controls.Stand();
                    yield return new WaitForSeconds(BreathOutside);
                    continue;
                }
                if (_slowOne && !Here.Me.isInsideFactory && !Here.Me.twoHanded && How(0).Load < Explorer.GoodLoad && _waits < Waits)
                {
                    _slowOne = false;
                    _watched = false;
                    Tell($"waits outside the door until the slow one is gone, {++_waits} of {Waits}");
                    Controls.Stand();
                    yield return new WaitForSeconds(SlowBreath);
                    continue;
                }
                _slowOne = false;
                _fled = false;
                emptyRounds = Here.Carried.Any(i => i.itemProperties.isScrap) ? 0 : emptyRounds + 1;
                yield return ToTheShip();
                if (Here.OnShip && !_powerless && Eyes.Gates().Count > 0 && Here.DayPart + ((GateTrip + 0.3f) * home * DayPerMetre) < Aboard)
                {
                    var gates = Eyes.Gates();
                    Tell($"types the codes of the gates it saw shut: {string.Join(", ", gates.Select(g => g.Name).Distinct())}");
                    yield return TerminalTools.Type(string.Join(";", gates.Select(g => g.Name).Distinct()));
                    gates.ForEach(Eyes.Inside.Opened);
                    opened = true;
                    _workedOut = false;
                    _watched = false;
                    emptyRounds = 0;
                }
                var more = Eyes.Inside.Of(Sort.Scrap).Any(s => !Eyes.Inside.GivenUp(s.Id));
                entrance = ((emptyRounds > 0 && !more) || _watched) && doors.Count > 1 ? doors.First(d => d.entranceId != door.entranceId).entranceId : door.entranceId;
                if (Here.OnShip && _workedOut && doors.Count < 2)
                {
                    Tell("stays aboard: nothing more to find by the only door");
                    break;
                }
                _watched = false;
            }
            Tell(Here.Me.isPlayerDead ? $"died: {Here.Me.causeOfDeath}, last stood at {_ground}, on the way to {_goal}, near {Near()}" : "the day's work is done");
        }

        /// <summary>At the Company: sells what brings the credits wanted.</summary>
        public static IEnumerator Sell(int wanted)
        {
            _health = Here.Me.health;
            Eyes.Begin();
            yield return Errands.Sell(wanted, Tell);
            Tell(Here.Me.isPlayerDead ? $"died: {Here.Me.causeOfDeath}" : "the selling is done");
        }

        private static float DayPerSecond => Here.Clock.globalTimeSpeedMultiplier * Here.Round.currentLevel.DaySpeedMultiplier / Here.Clock.totalTime;

        private static float DayPerMetre => DayPerSecond / 3.6f;

        private static IEnumerator Indoors(float toShip)
        {
            var last = "";
            while (Here.Alive && Here.Me.isInsideFactory && Here.Landed)
            {
                foreach (var gate in Eyes.Gates().Where(g => _gates.Add(g.Id)))
                {
                    Tell($"sees gate {gate.Name} shut");
                }
                var times = _still.Times(Eyes.Of(Here.Feet), Time.time);
                if (times > 0)
                {
                    yield return WayOff(times);
                }
                Eyes.Weigh();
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

        /// <summary>
        /// It stood still here, whatever held it up. Each time about the same place it drops more of what it believes, and
        /// tries something else: other steps, the jumps it leaves out by daylight, a way by another place.
        /// </summary>
        /// <param name="lost">Nothing is left to do that it knows of: all it has looked at is looked at again.</param>
        private static IEnumerator WayOff(int times, bool lost = false)
        {
            var ground = Eyes.Known.Ground;
            Tell($"stands still at {Here.Feet}, {times} times here: tries another way");
            yield return GetDown();
            ground.Changed();
            if (lost)
            {
                _lostAt = Time.time;
                ground.LookAgain();
            }
            else if (times > 1)
            {
                ground.Unshut(Eyes.Of(Here.Feet), 5);
            }
            if (times > 1)
            {
                Eyes.Stranded = true;
                Eyes.Weigh();
                var places = ground.From(Eyes.Of(Here.Feet), Here.Me.twoHanded, Eyes.Dangers()).All()
                    .Where(p => p.metres > 4 && p.metres < 6 + (4 * times))
                    .Select(p => Eyes.Of(p.place))
                    .ToList();
                if (places.Count > 0)
                {
                    var late = Time.time + 12;
                    yield return Moves.WalkTo(places[Dice.Next(places.Count)], 0.8f, new Outcome(), () => Interrupted(0) ?? (Time.time > late ? "takes too long" : null));
                }
            }
            yield return LookAround();
        }

        private static IEnumerator Do(Act act, float toShip)
        {
            var end = new Outcome();
            _reason = null;
            var known = Eyes.Known;
            _goal = act.Deed == Deed.Take ? Eyes.Of(act.Thing!.Place) : act.Place == null ? (Vector3?)null : Eyes.Of(act.Place.Value);
            switch (act.Deed)
            {
                case Deed.Take:
                    var since = Time.time;
                    var piece = Eyes.Piece(act.Thing!.Id);
                    if (!Strayed())
                    {
                        yield return Moves.Grab(piece!, end, () => Interrupted(toShip) ?? (Strayed() ? "it isn't where it was seen" : null));
                    }
                    if (end.Ok)
                    {
                        Worths[piece!.GetInstanceID()] = Nature.Worth(act.Thing);
                        known.Forget(act.Thing.Id);
                        _still.Rest();
                        Tell($"took {piece!.itemProperties.itemName} ({piece.scrapValue})");
                        if (act.Thing.Name == "Apparatus")
                        {
                            // The power goes with it, and without power every gate opens.
                            _powerless = true;
                            Eyes.Gates().ForEach(known.Opened);
                        }
                        yield return Hands.Light(true);
                    }
                    else if (_reason == null && Strayed())
                    {
                        // Something carried it off, which shows only from where it was seen.
                        var spot = Paths.Floor(Eyes.Of(act.Thing.Place), 3);
                        if (spot != null)
                        {
                            yield return Moves.WalkTo(spot.Value, 2, new Outcome(), () => Interrupted(toShip));
                        }
                        if (_reason == null)
                        {
                            yield return LookAround();
                            if (known.Find(act.Thing.Id) is Thing still && still.At < since)
                            {
                                known.Forget(act.Thing.Id);
                            }
                            Tell($"the {act.Thing.Name} isn't where it was seen");
                        }
                    }
                    else if (_reason == null)
                    {
                        known.GiveUp(act.Thing.Id);
                        Tell($"left {act.Thing.Name}: {end.Why}");
                    }
                    break;

                    bool Strayed()
                    {
                        return piece == null || known.Find(act.Thing!.Id) is not Thing seen || Vector3.Distance(piece.transform.position, Eyes.Of(seen.Place)) > Stray;
                    }
                case Deed.Explore:
                    var goal = Eyes.Of(act.Place!.Value);
                    // Seen into from afar, an opening needs no visit.
                    var opens = Time.time + 0.5f;
                    var seenInto = false;
                    var late = Time.time + 6 + (act.Metres / SlowestWalk);
                    yield return Moves.WalkTo(goal, 0.9f, end, () =>
                    {
                        if (Time.time > opens)
                        {
                            opens = Time.time + 0.4f;
                            seenInto = !known.Ground.Opens(act.Place.Value);
                        }
                        return Interrupted(toShip) ?? (seenInto ? "seen into" : Time.time > late ? "takes too long" : null);
                    }, onwards: true);
                    if (_reason == null && !seenInto)
                    {
                        if (!end.Ok)
                        {
                            Tell($"not there: {end.Why}, at {Here.Feet}");
                        }
                        yield return StepOn(act.Place.Value);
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
                    _still.Rest();
                    known.GiveUp(act.Thing.Id);
                    known.Ground.Changed();
                    yield return LookAround();
                    break;
                case Deed.Ride:
                    yield return Ride(act, end);
                    Tell($"rode the elevator: {end.Ok} {end.Why}");
                    break;
                case Deed.GoOut:
                    _slowOne = act.Passes;
                    if (act.Why.Contains(" away, doing"))
                    {
                        _alarms++;
                        _fled = true;
                    }
                    _watched |= act.Why.Contains("way out") || act.Why.Contains("nothing more");
                    _workedOut = act.Why.Contains("nothing more");
                    var exit = Eyes.Entrances().FirstOrDefault(d => d.entranceId == act.Thing!.Id - 1);
                    if (exit == null)
                    {
                        known.Forget(act.Thing!.Id);
                        break;
                    }
                    yield return Moves.GoThrough(exit, end, () => !act.Forced && CutOff(exit.entrancePoint.position) ? "the way out is cut off" : Eyes.Known.Of(Sort.Monster).Any(m => m.Name == "Spring" && !m.Heard && m.At > Time.time - 0.5f && Vector3.Distance(Eyes.Of(m.Place), Here.Feet) < 12) ? "it is watched" : null);
                    if (!end.Ok)
                    {
                        Tell($"not out: {end.Why}");
                    }
                    break;
                case Deed.Hide:
                    var enough = Every(3f);
                    yield return Moves.WalkTo(Eyes.Of(act.Place!.Value), act.Thing?.Sort == Sort.Trap ? 0.3f : 0.7f, end, () =>
                    {
                        Controls.Sprint |= act.Thing?.Sort == Sort.Trap;
                        return enough();
                    });
                    Tell($"at {Vector3.Distance(Eyes.Of(act.Place.Value), Here.Feet):0.0} m from there: {end.Why}");
                    if (end.Ok)
                    {
                        _still.Rest();
                        Controls.LookAt(Eyes.Of(act.Thing!.Place));
                        yield return new WaitForSeconds(0.8f);
                        Controls.LookAhead();
                    }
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
                    yield return new WaitForSeconds(act.Deed == Deed.Freeze ? 0.6f : 1f);
                    if (act.Deed == Deed.StandStill)
                    {
                        Eyes.Stranded = true;
                        yield return WayOff(_still.Stuck(Eyes.Of(Here.Feet)), lost: true);
                    }
                    else
                    {
                        _still.Rest();
                    }
                    break;
            }
            if (end.Why.StartsWith("stuck") && Here.Alive)
            {
                yield return WayOff(_still.Stuck(Eyes.Of(Here.Feet)));
            }
        }

        /// <summary>At an opening it looks where the floor leads on, down a stair or around a corner; what no look shows, it feels with its feet.</summary>
        private static IEnumerator StepOn(System.Numerics.Vector3 opening)
        {
            var known = Eyes.Known;
            for (var steps = 0; steps <= Gropes && Here.Alive; steps++)
            {
                var onward = known.Ground.Onward(steps == 0 ? opening : Eyes.Of(Here.Feet));
                if (onward == null)
                {
                    yield break;
                }
                var (to, stairs) = onward.Value;
                if (!stairs && Time.time > _lostAt + Lost)
                {
                    // A look around shows it, or it is a nook.
                    yield break;
                }
                var spot = Eyes.Of(to);
                Controls.LookAt(spot + (Vector3.down * (stairs ? 0.6f : 0)));
                yield return new WaitForSeconds(0.35f);
                if (Explorer.Alarm(known, How(0)) != null)
                {
                    yield break;
                }
                if (known.Ground.Onward(steps == 0 ? opening : Eyes.Of(Here.Feet))?.to != to)
                {
                    continue;
                }
                if (steps == Gropes || Moves.Flat(spot, Here.Feet) > 2 || Eyes.Dangers().Any(d => Vector3.Distance(Eyes.Of(d.Center), spot) < 3))
                {
                    yield break;
                }
                yield return Moves.WalkStraight(spot, 0.25f, new Outcome(), 0.9f);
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

        /// <summary>On a rail or a pipe no way starts: steps off it onto floor it has seen.</summary>
        private static IEnumerator GetDown()
        {
            var known = Eyes.Known;
            var tried = new List<Vector3>();
            for (var tries = 0; tries < 6 && Here.Alive && Room() < Cramped; tries++)
            {
                var spot = known.Ground.Near(Eyes.Of(Here.Feet), 5)
                    .Select(Eyes.Of)
                    .Where(p => Moves.Flat(p, Here.Feet) > 0.5f && tried.All(t => Vector3.Distance(t, p) > 1.2f))
                    .Select(p => (Vector3?)p)
                    .FirstOrDefault();
                if (spot == null)
                {
                    yield break;
                }
                tried.Add(spot.Value);
                Controls.LookAhead();
                if (tries % 2 == 1)
                {
                    Controls.WalkTowards(spot.Value);
                    Controls.Press(UnityEngine.InputSystem.Key.Space);
                }
                yield return Moves.WalkStraight(spot.Value, 0.3f, new Outcome(), 1.8f);
                Tell($"steps down towards {spot.Value}, now at {Here.Feet}");
            }

            int Room()
            {
                return known.Ground.From(Eyes.Of(Here.Feet), Here.Me.twoHanded, Eyes.Dangers()).All().Take(Cramped).Count();
            }
        }

        private static IEnumerator Ride(Act act, Outcome end)
        {
            var lift = Eyes.Elevator(act.Thing!.Id);
            if (lift == null)
            {
                end.Failed("the elevator is out of sight");
                yield break;
            }
            var walk = new Outcome();
            yield return Moves.WalkTo(lift.Landing, 2.5f, walk);
            if (!lift.Here && !lift.Moves)
            {
                var call = lift.Call;
                if (call == null)
                {
                    end.Failed("no button to call it in reach");
                    Eyes.Known.GiveUp(act.Thing.Id);
                    yield break;
                }
                yield return Moves.Use(call, () => lift.Moves, new Outcome(), 5);
            }
            yield return Standing(() => !lift.Here, 40);
            yield return Moves.WalkStraight(lift.Cabin, 0.5f, walk, 5);
            var button = lift.Button;
            if (!walk.Ok || button == null)
            {
                end.Failed(button == null ? "no button in the cabin" : $"not in the cabin: {walk.Why}");
                Eyes.Known.GiveUp(act.Thing.Id);
                yield break;
            }
            Eyes.Riding = true;
            yield return new WaitForSeconds(0.5f);
            yield return Moves.Use(button, () => lift.Moves, end, 6);
            yield return Standing(() => lift.Moves, 40);
            yield return new WaitForSeconds(1.5f);
            Eyes.Riding = false;
            _still.Rest();
            // Where it came from is worked through: the elevator leads nowhere new any more.
            Eyes.Known.GiveUp(act.Thing.Id);
            Eyes.Known.Ground.Changed();
            yield return LookAround();
        }

        private static IEnumerator Standing(Func<bool> wait, float limit)
        {
            Controls.Stand();
            var until = Time.time + limit;
            while (Here.Alive && Time.time < until && wait())
            {
                yield return null;
            }
        }

        private static IEnumerator LookAround()
        {
            var yaw = Here.Me.thisPlayerBody.eulerAngles.y;
            // Down as well as ahead: stairs lead on below the view. Only to where seen floor ends: the rest was seen in walking.
            foreach (var (turn, down) in new[] { (0f, 45f), (80f, 15f), (150f, 40f), (220f, 15f), (290f, 40f) })
            {
                if (Eyes.Unseen(Quaternion.Euler(0, yaw + turn, 0)) < Worth)
                {
                    continue;
                }
                Controls.Stand();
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
                if (Here.DayPart > Aboard - LastTrip || Eyes.Known.Of(Sort.Monster).Any(m => m.At > Time.time - 60 && Nature.Of(m.Name, m.Doing).answer != Response.Avoid))
                {
                    yield return Hands.ShipDoor(open: false);
                }
                yield return Hands.DropScrap(end);
                yield return Hands.Charge(new Outcome());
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
            else if (_goal != null && Time.time > _cutChecked + 0.8f)
            {
                _cutChecked = Time.time;
                _reason = Explorer.Cut(Eyes.Known, How(toShip), Eyes.Of(_goal.Value));
            }
            return _reason;
        }

        private static bool CutOff(Vector3 goal)
        {
            if (Time.time < _cutChecked + 0.8f)
            {
                return false;
            }
            _cutChecked = Time.time;
            return Explorer.Blocked(Eyes.Known, How(0), Eyes.Of(goal));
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
                Load = Here.Carried.Where(i => i.itemProperties.isScrap).Sum(i => Expected(i) ?? Nature.Unscanned),
                DayPart = Here.DayPart,
                DayPerMetre = DayPerMetre,
                DoorToShip = toShip,
                TypesCodes = !_powerless,
                Aboard = Aboard,
                Now = Time.time,
            };
        }

        /// <summary>What one took a carried piece for when it was picked up, or null.</summary>
        private static int? Expected(GrabbableObject item)
        {
            return Worths.TryGetValue(item.GetInstanceID(), out var worth) ? worth : (int?)null;
        }

        /// <summary>The monsters noticed a moment ago, how far off and what they do.</summary>
        private static string Near()
        {
            return string.Join("; ", Eyes.Known.Of(Sort.Monster)
                .Where(m => m.At > Time.time - 10)
                .Select(m => $"{m.Name} {Vector3.Distance(Eyes.Of(m.Place), _ground):0} m, doing {m.Doing}")
                .DefaultIfEmpty("nothing in sight"));
        }

        /// <summary>Once a frame: writes down what hurt.</summary>
        public static void Tick()
        {
            if (Busy && Time.unscaledDeltaTime > 1.5f)
            {
                Tell($"the game stood still for {Time.unscaledDeltaTime:0.0} s");
            }
            if (Busy && Here.Alive && Here.Me.thisController.isGrounded)
            {
                _ground = Here.Feet;
            }
            if (Busy && Eyes.Open && Here.Alive && Here.Me.isInsideFactory && Time.time > _held + 0.5f)
            {
                _held = Time.time;
                var now = Here.Carried;
                if (_carried.Count > now.Count + 1 || (_carried.Count > 0 && now.Count == 0))
                {
                    Eyes.Fell(_carried.Except(now), Expected);
                    Tell($"dropped {string.Join(", ", _carried.Except(now).Select(i => i.itemProperties.itemName))}");
                }
                _carried = now;
            }
            if (!Busy || !Eyes.Open || Here.Me.health == _health)
            {
                return;
            }
            if (Here.Me.health < _health)
            {
                Tell($"hurt: {_health} to {Here.Me.health} health; {Near()}");
                if (!Here.Me.isInsideFactory && Near().Contains("Bees"))
                {
                    _stung = Time.time;
                }
            }
            _health = Here.Me.health;
        }

        private static void Tell(string what)
        {
            Log.Add($"{Here.ClockText()} {what}");
        }
    }
}
