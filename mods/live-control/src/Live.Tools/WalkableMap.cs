#nullable enable
using System.Collections.Generic;
using System.Linq;
using Live.Tools.Thinking;
using UnityEngine;
using UnityEngine.AI;
using Numbers = System.Numerics.Vector3;

namespace Live.Tools
{
    /// <summary>The game's walkable map as a person can use it. It is made for the monsters, who also jump up walls.</summary>
    internal static class WalkableMap
    {
        // Crossings open and close with doors and hazards, seldom.
        private const float ReadsEvery = 2f;
        private const string SmallSpace = "SmallSpace";
        private const string Climb = "Climb";

        // The facility lies some 200 m under the moon's ground, and no crossing joins the two.
        private const float OneSide = 80f;

        // From here, in front of a ladder, a jump clears the edge above it.
        private const float RunUp = 1.75f;

        private const float Nearby = 5f;

        // Lower than this, a way down can lead in under something.
        private const float Storey = 3f;

        // A layer that stops the body, but nobody stands on a rail across a pit.
        private const string Rail = "Railing";

        // What lies between two crossings seldom changes. Each stretch is looked at again at a time of its own.
        private const float Remembered = 10f;

        // No ground for a person: the first two are crossings only, the third is where only small monsters fit. The other
        // kinds are ground too: the ship's floor is of the same kind as the ladder to it.
        private static readonly string[] NoGround = { "Jump", Climb, SmallSpace };

        private static readonly NavMeshPath Path = new NavMeshPath();
        private static List<(Crossing crossing, int kind)> _crossings = new List<(Crossing, int)>();
        private static readonly Dictionary<(Numbers from, Numbers to, bool bothHands), (float until, IReadOnlyList<Numbers>? way)> Stretches =
            new Dictionary<(Numbers, Numbers, bool), (float, IReadOnlyList<Numbers>?)>();
        // The last way to a place: from nearby, the next one is about as long.
        private static readonly Dictionary<(Numbers to, bool bothHands), (Numbers from, float metres)> Lately = new Dictionary<(Numbers, bool), (Numbers, float)>();
        private static readonly Dictionary<(Vector3 from, Vector3 to), (float gap, float barrier)> Between = new Dictionary<(Vector3, Vector3), (float, float)>();

        // Ladders the map leaves out: a way that the map gives can be longer than one over these.
        private static List<Crossing> _unlinked = new List<Crossing>();
        private static float _read = float.NegativeInfinity;

        // Not Unity's, which the game draws from.
        private static readonly System.Random Dice = new System.Random();

        /// <summary>The corners of the shortest way between two places on the map, or null where a person can't get there.</summary>
        /// <param name="bothHands">Whether the player carries a piece that takes both hands: most ladders are closed then.</param>
        public static IReadOnlyList<Vector3>? Way(Vector3 start, Vector3 end, bool bothHands)
        {
            var all = All();
            var ground = NavMesh.AllAreas & ~Kind(SmallSpace);
            var corners = Calculate(start, end, ground);
            if (corners == null && !OverLadders())
            {
                return null;
            }
            var barred = all.Where(c => !c.crossing.Passable(bothHands)).ToList();
            var most = float.PositiveInfinity;
            if (corners != null && Barred(corners, ground) == null)
            {
                most = Thinking.Way.Length(corners);
                if (!_unlinked.Any(c => c.Passable(bothHands) && Numbers.Distance(Of(start), c.From) + Numbers.Distance(c.From, c.To) + Numbers.Distance(c.To, Of(end)) < most))
                {
                    return corners.Select(Of).ToArray();
                }
            }
            // The open crossings of the kinds that are no ground are taken one by one.
            var kinds = NoGround.Aggregate(NavMesh.AllAreas, (mask, name) => mask & ~Kind(name));
            var open = all.Where(c => c.crossing.Passable(bothHands) && (kinds & (1 << c.kind)) == 0 && Mathf.Abs(c.crossing.From.Y - start.y) < OneSide).Select(c => c.crossing).ToList();
            IReadOnlyList<Numbers>? found = null;
            var goal = (Of(end), bothHands);
            if (Lately.TryGetValue(goal, out var lately) && Numbers.Distance(lately.from, Of(start)) < Nearby && lately.metres + (2 * Nearby) < most)
            {
                var about = lately.metres + (2 * Nearby);
                found = Crossings.Shortest(Of(start), Of(end), open, Walk, about);
                if (found != null && Thinking.Way.Length(found) > about)
                {
                    // What was left out may lead there on a shorter one.
                    found = null;
                }
            }
            found ??= Crossings.Shortest(Of(start), Of(end), open, Walk, most);
            if (most < (found == null ? float.PositiveInfinity : Thinking.Way.Length(found)))
            {
                found = corners;
            }
            if (found == null)
            {
                Lately.Remove(goal);
                return null;
            }
            if (Lately.Count > 500)
            {
                Lately.Clear();
            }
            Lately[goal] = (Of(start), Thinking.Way.Length(found));
            return found.Select(Of).ToArray();

            // Where the map has no way at all, one has to start at a ladder it leaves out and end at one.
            bool OverLadders()
            {
                var near = _unlinked.Where(c => c.Passable(bothHands) && Mathf.Abs(c.From.Y - start.y) < OneSide).ToList();
                return near.Any(c => Calculate(start, Of(c.From), ground) != null) && near.Any(c => Calculate(Of(c.To), end, ground) != null);
            }

            IReadOnlyList<Numbers>? Walk(Numbers from, Numbers to)
            {
                if (from == Of(start))
                {
                    return Look(from, to);
                }
                var stretch = (from, to, bothHands);
                if (!Stretches.TryGetValue(stretch, out var known) || Time.realtimeSinceStartup > known.until)
                {
                    known = (Time.realtimeSinceStartup + (Remembered * (1 + (float)Dice.NextDouble())), Look(from, to));
                    Stretches[stretch] = known;
                }
                return known.way;
            }

            IReadOnlyList<Numbers>? Look(Numbers from, Numbers to)
            {
                var walked = kinds;
                while (true)
                {
                    var way = Calculate(Of(from), Of(to), walked);
                    var across = way == null ? null : Barred(way, walked);
                    if (across == null)
                    {
                        return way;
                    }
                    // Another way, without the kind of ground this crossing counts as.
                    walked &= ~(1 << across.Value);
                }
            }

            // The kind of a crossing on the way that is closed to a person. A crossing of a kind that was not walked
            // is only passed close by.
            int? Barred(IReadOnlyList<Numbers> way, int walked)
            {
                foreach (var (crossing, kind) in barred)
                {
                    if ((walked & (1 << kind)) != 0 && !Crossings.Leads(way, new[] { crossing }))
                    {
                        return kind;
                    }
                }
                return null;
            }
        }

        /// <summary>Looks at everything anew: another facility stands, or a door was unlocked in this one.</summary>
        public static void Forget()
        {
            Stretches.Clear();
            Lately.Clear();
            Between.Clear();
            _read = float.NegativeInfinity;
        }

        /// <summary>The mask of one kind of ground; empty where the game has none of that name.</summary>
        private static int Kind(string name)
        {
            var kind = NavMesh.GetAreaFromName(name);
            return kind < 0 ? 0 : 1 << kind;
        }

        private static IReadOnlyList<Numbers>? Calculate(Vector3 start, Vector3 end, int kinds)
        {
            // The ends of a crossing are named a little off the map.
            if (!NavMesh.SamplePosition(start, out var from, 2f, kinds)
                || !NavMesh.SamplePosition(end, out var to, 2f, kinds)
                || !NavMesh.CalculatePath(from.position, to.position, kinds, Path)
                || Path.corners.Length == 0)
            {
                return null;
            }
            var corners = Path.corners;
            var arrives = Path.status == NavMeshPathStatus.PathComplete || Vector3.Distance(corners[corners.Length - 1], to.position) < 1f;
            return arrives ? corners.Select(Of).ToArray() : null;
        }

        /// <summary>Every direction of every crossing, and the kind of ground it counts as.</summary>
        public static IReadOnlyList<(Crossing crossing, int kind)> All()
        {
            if (Time.realtimeSinceStartup < _read + ReadsEvery)
            {
                return _crossings;
            }
            _read = Time.realtimeSinceStartup;
            var ladders = Object.FindObjectsByType<InteractTrigger>(FindObjectsSortMode.None)
                .Where(t => t.isLadder && t.interactable && t.bottomOfLadderPosition != null && t.topOfLadderPosition != null)
                .ToList();
            var small = NavMesh.GetAreaFromName(SmallSpace);
            var linked = new HashSet<InteractTrigger>();
            var crossings = Object.FindObjectsByType<OffMeshLink>(FindObjectsSortMode.None)
                .Where(l => l.activated && l.startTransform != null && l.endTransform != null)
                .SelectMany(l =>
                {
                    var from = Grounded(l.startTransform.position);
                    var to = Grounded(l.endTransform.position);
                    var ladder = Ladder(ladders, from, to);
                    if (ladder != null)
                    {
                        linked.Add(ladder);
                    }
                    var there = Made(from, to, ladder, l.area == small);
                    var back = Made(to, from, ladder, l.area == small);
                    return l.biDirectional ? new (Crossing crossing, int kind)[] { (there, l.area), (back, l.area) } : new (Crossing crossing, int kind)[] { (there, l.area) };
                })
                .ToList();
            // The map leaves some ladders out: the ship's rear one stands on every moon and is linked on few.
            var climb = NavMesh.GetAreaFromName(Climb);
            var onMap = crossings.Count;
            foreach (var ladder in ladders)
            {
                var low = Grounded(ladder.bottomOfLadderPosition.position);
                var high = Grounded(ladder.topOfLadderPosition.position);
                if (!linked.Contains(ladder))
                {
                    crossings.Add((Made(low, high, ladder, false), climb));
                    crossings.Add((Made(high, low, ladder, false), climb));
                }
                // A short one can be jumped instead, with both hands full.
                var jump = Made(Grounded(InFrontOf(ladder, RunUp)), high, null, false);
                if (jump.Passable(bothHands: true))
                {
                    crossings.Add((jump, climb));
                }
            }
            if (!crossings.Select(c => c.crossing).SequenceEqual(_crossings.Select(c => c.crossing)))
            {
                Stretches.Clear();
                Lately.Clear();
            }
            _crossings = crossings;
            _unlinked = crossings.Skip(onMap).Select(c => c.crossing).ToList();
            return _crossings;
        }

        /// <summary>A place so far from the ladder's foot, on the side one climbs it from.</summary>
        public static Vector3 InFrontOf(InteractTrigger ladder, float metres)
        {
            var foot = ladder.bottomOfLadderPosition.position;
            var away = foot - ladder.topOfLadderPosition.position;
            away.y = 0;
            return foot + (away.normalized * metres);
        }

        private static Crossing Made(Vector3 from, Vector3 to, InteractTrigger? ladder, bool tight)
        {
            return new Crossing(Of(from), Of(to), ladder != null, ladder != null && WithBothHandsFull(ladder), tight, Lies(from, to).gap, Lies(from, to).barrier);
        }

        /// <summary>What lies between the ends of a crossing. Looked at once, as walls and pits stay.</summary>
        private static (float gap, float barrier) Lies(Vector3 from, Vector3 to)
        {
            if (!Between.TryGetValue((from, to), out var lies))
            {
                if (Between.Count > 2000)
                {
                    // Those of earlier moons.
                    Between.Clear();
                }
                lies = (Gap(from, to), Barrier(from, to));
                Between[(from, to)] = lies;
            }
            return lies;
        }

        /// <summary>What stops a player's body. The game's own mask lacks the rails and some of the platforms.</summary>
        public static int Solid => StartOfRound.Instance.collidersAndRoomMaskAndDefault | LayerMask.GetMask(Rail, "DecalStickableSurface", "MiscLevelGeometry");

        /// <summary>How high above the ground at <paramref name="from"/> the feet have to get to pass, or infinity where nobody does.</summary>
        private static float Barrier(Vector3 from, Vector3 to)
        {
            const float Step = 0.1f;
            // Room for somebody who ducks, over the rail or under a beam.
            const float Body = 1f;
            // Under a roof or a bridge nobody lands who falls from above it. A ladder's foot can stand under the edge
            // itself, and one lands a step further out.
            if (from.y - to.y > Storey && Covered(from.y, to) && Covered(from.y, to + new Vector3(to.x - from.x, 0, to.z - from.z).normalized))
            {
                return float.PositiveInfinity;
            }
            // What is open below the ledge one gets onto doesn't help.
            var lowest = Mathf.Max(0.3f, to.y - from.y + 0.05f);
            var free = 0f;
            for (var height = lowest; height < Crossing.Clears + Body + Step; height += Step)
            {
                var up = Vector3.up * height;
                var end = new Vector3(to.x, from.y, to.z);
                if (Physics.Linecast(from + up, end + up, Solid, QueryTriggerInteraction.Ignore))
                {
                    free = 0;
                }
                else if ((free += Step) >= Body)
                {
                    var bottom = height - free;
                    return bottom < 0.35f ? 0 : bottom + Step;
                }
            }
            return float.PositiveInfinity;
        }

        /// <summary>Whether a roof or a deck lies over a place, below the height one falls from.</summary>
        private static bool Covered(float height, Vector3 place)
        {
            // On what is lower than a person, one lands.
            const float Standing = 2.5f;
            return Physics.Linecast(new Vector3(place.x, height + 0.3f, place.z), place + (Vector3.up * Standing), Solid, QueryTriggerInteraction.Ignore);
        }

        /// <summary>The widest stretch between two places with no ground under it.</summary>
        private static float Gap(Vector3 from, Vector3 to)
        {
            const float Step = 0.25f;
            var ahead = new Vector3(to.x - from.x, 0, to.z - from.z);
            var high = Mathf.Max(from.y, to.y) + 1f;
            var deep = high - Mathf.Min(from.y, to.y) + 1.5f;
            var steps = Mathf.CeilToInt(ahead.magnitude / Step);
            var run = 0;
            var widest = 0;
            for (var i = 1; i < steps; i++)
            {
                var above = new Vector3(from.x, high, from.z) + (ahead * i / steps);
                var ground = Physics.Raycast(above, Vector3.down, deep, Solid & ~LayerMask.GetMask(Rail), QueryTriggerInteraction.Ignore);
                run = ground ? 0 : run + 1;
                widest = Mathf.Max(widest, run);
            }
            return widest * Step;
        }

        /// <summary>Whether the game lets a player use the ladder who carries a piece that takes both hands. For a press of E it asks for both of these.</summary>
        public static bool WithBothHandsFull(InteractTrigger ladder)
        {
            return ladder.twoHandedItemAllowed && !ladder.specialCharacterAnimation;
        }

        /// <summary>The end of a crossing at the height of the ground there: some hang on the ladder, a metre up.</summary>
        private static Vector3 Grounded(Vector3 end)
        {
            return NavMesh.SamplePosition(end, out var ground, 2f, NavMesh.AllAreas) ? new Vector3(end.x, ground.position.y, end.z) : end;
        }

        /// <summary>The ladder that stands at the lower end and reaches the upper one.</summary>
        private static InteractTrigger? Ladder(List<InteractTrigger> ladders, Vector3 one, Vector3 other)
        {
            var low = one.y < other.y ? one : other;
            var high = one.y < other.y ? other : one;
            return ladders
                .Where(t => Vector3.Distance(t.bottomOfLadderPosition.position, low) < 3.5f && Mathf.Abs(t.topOfLadderPosition.position.y - high.y) < 2.5f)
                .OrderBy(t => Vector3.Distance(t.bottomOfLadderPosition.position, low))
                .FirstOrDefault();
        }

        private static Numbers Of(Vector3 v)
        {
            return new Numbers(v.x, v.y, v.z);
        }

        public static Vector3 Of(Numbers v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }
    }
}
