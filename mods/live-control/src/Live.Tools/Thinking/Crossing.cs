#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>One direction of a jump, a drop or a ladder that joins two pieces of the walkable map. The game's monsters take them all; a person can't.</summary>
    public readonly struct Crossing
    {
        /// <summary>How high a person gets by jumping: a jump in the game peaks 2.38 m up and lands on a deck 2.19 m up.</summary>
        public const float Leap = 2.25f;

        /// <summary>How deep a person falls unhurt. The game takes health from 38 m/s on, which is a drop of 18 m.</summary>
        public const float SafeDrop = 15f;

        public Crossing(Vector3 from, Vector3 to, bool ladder = false, bool ladderWithFullHands = false, bool tight = false)
        {
            From = from;
            To = to;
            Ladder = ladder;
            LadderWithFullHands = ladderWithFullHands;
            Tight = tight;
        }

        public Vector3 From { get; }

        public Vector3 To { get; }

        public bool Ladder { get; }

        /// <summary>The game lets a player with a two-handed piece on some ladders only.</summary>
        public bool LadderWithFullHands { get; }

        /// <summary>Only small monsters fit through.</summary>
        public bool Tight { get; }

        public bool Passable(bool bothHands)
        {
            if (Tight)
            {
                return false;
            }
            var up = To.Y - From.Y;
            return (up <= Leap && up >= -SafeDrop) || (Ladder && (LadderWithFullHands || !bothHands));
        }

        /// <summary>Whether a way goes from one corner to the next by this crossing.</summary>
        public bool Joins(Vector3 corner, Vector3 next)
        {
            return Near(corner, From) && Near(next, To);
        }

        private static bool Near(Vector3 corner, Vector3 end)
        {
            // The map lies a little above or below the place the crossing names.
            return new Vector2(corner.X - end.X, corner.Z - end.Z).Length() < 0.7f && Math.Abs(corner.Y - end.Y) < 1.5f;
        }
    }

    public static class Crossings
    {
        /// <summary>Whether a person can go the way: it takes none of the crossings that only monsters can.</summary>
        public static bool Leads(IReadOnlyList<Vector3> corners, IEnumerable<Crossing> closed)
        {
            return !closed.Any(c => Enumerable.Range(1, Math.Max(0, corners.Count - 1)).Any(i => c.Joins(corners[i - 1], corners[i])));
        }

        /// <summary>The shortest way over the crossings given, or null where none leads.</summary>
        /// <param name="walk">The way between two places without any of them, or null.</param>
        public static IReadOnlyList<Vector3>? Shortest(Vector3 from, Vector3 to, IReadOnlyList<Crossing> open, Func<Vector3, Vector3, IReadOnlyList<Vector3>?> walk)
        {
            // The place behind each crossing, how far it is by the best way so far, and that way.
            var reached = new (float metres, IReadOnlyList<Vector3> corners)?[open.Count];
            var done = new bool[open.Count];
            (float metres, IReadOnlyList<Vector3> corners)? best = null;
            var at = from;
            (float metres, IReadOnlyList<Vector3> corners) here = (0, new[] { from });
            while (true)
            {
                Try(here, at, to, corners => best = Better(best, corners));
                for (var i = 0; i < open.Count; i++)
                {
                    var crossing = open[i];
                    var least = here.metres + Vector3.Distance(at, crossing.From) + Vector3.Distance(crossing.From, crossing.To);
                    if (done[i] || (reached[i] != null && reached[i]!.Value.metres <= least) || (best != null && best.Value.metres <= least))
                    {
                        continue;
                    }
                    Try(here, at, crossing.From, corners => reached[i] = Better(reached[i], corners.Append(crossing.To).ToArray()));
                }
                var next = -1;
                for (var i = 0; i < open.Count; i++)
                {
                    if (!done[i] && reached[i] != null && (next < 0 || reached[i]!.Value.metres < reached[next]!.Value.metres))
                    {
                        next = i;
                    }
                }
                if (next < 0 || (best != null && best.Value.metres <= reached[next]!.Value.metres))
                {
                    return best?.corners;
                }
                done[next] = true;
                at = open[next].To;
                here = reached[next]!.Value;
            }

            void Try((float metres, IReadOnlyList<Vector3> corners) before, Vector3 start, Vector3 end, Action<IReadOnlyList<Vector3>> found)
            {
                var way = walk(start, end);
                if (way != null)
                {
                    found(before.corners.Concat(way.Skip(1)).ToArray());
                }
            }
        }

        private static (float metres, IReadOnlyList<Vector3> corners)? Better((float metres, IReadOnlyList<Vector3> corners)? known, IReadOnlyList<Vector3> corners)
        {
            var metres = Way.Length(corners);
            return known != null && known.Value.metres <= metres ? known : (metres, corners);
        }
    }
}
