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

        // The other kinds are ground too: the ship's floor is of the same kind as the ladder to it.
        private static readonly string[] OnlyCrossings = { "Jump", "Climb" };

        private static readonly NavMeshPath Path = new NavMeshPath();
        private static List<(Crossing crossing, int kind)> _crossings = new List<(Crossing, int)>();
        private static float _read = float.NegativeInfinity;

        /// <summary>The corners of the shortest way between two places on the map, or null where a person can't get there.</summary>
        /// <param name="bothHands">Whether the player carries a piece that takes both hands: most ladders are closed then.</param>
        public static IReadOnlyList<Vector3>? Way(Vector3 start, Vector3 end, bool bothHands)
        {
            var corners = Calculate(start, end, NavMesh.AllAreas);
            if (corners == null)
            {
                return null;
            }
            var all = All();
            var barred = all.Where(c => !c.crossing.Passable(bothHands)).Select(c => c.crossing).ToList();
            if (Crossings.Leads(corners, barred))
            {
                return corners.Select(Of).ToArray();
            }
            // Without the kinds that are crossings only; the open ones among them are taken one by one.
            var kinds = OnlyCrossings.Select(NavMesh.GetAreaFromName).Where(k => k >= 0).Aggregate(NavMesh.AllAreas, (mask, kind) => mask & ~(1 << kind));
            var open = all.Where(c => c.crossing.Passable(bothHands) && (kinds & (1 << c.kind)) == 0).Select(c => c.crossing).ToList();
            return Crossings.Shortest(Of(start), Of(end), open, Walk)?.Select(Of).ToArray();

            IReadOnlyList<Numbers>? Walk(Numbers from, Numbers to)
            {
                var way = Calculate(Of(from), Of(to), kinds);
                return way != null && Crossings.Leads(way, barred) ? way : null;
            }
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
            _crossings = Object.FindObjectsByType<OffMeshLink>(FindObjectsSortMode.None)
                .Where(l => l.activated && l.startTransform != null && l.endTransform != null)
                .SelectMany(l =>
                {
                    var from = Grounded(l.startTransform.position);
                    var to = Grounded(l.endTransform.position);
                    var ladder = Ladder(ladders, from, to);
                    var there = Made(from, to, ladder, l.area == small);
                    var back = Made(to, from, ladder, l.area == small);
                    return l.biDirectional ? new[] { (there, l.area), (back, l.area) } : new[] { (there, l.area) };
                })
                .ToList();
            return _crossings;
        }

        private static Crossing Made(Vector3 from, Vector3 to, InteractTrigger? ladder, bool tight)
        {
            return new Crossing(Of(from), Of(to), ladder != null, ladder != null && WithBothHandsFull(ladder), tight);
        }

        /// <summary>Whether the game lets a player use the ladder who carries a piece that takes both hands. It asks for both of these.</summary>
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
