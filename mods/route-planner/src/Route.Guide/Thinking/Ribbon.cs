using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Route.Guide.Thinking
{
    /// <summary>Turns the corners of a walk into the points of a line on the floor.</summary>
    public static class Ribbon
    {
        // Where the way doubles back, a true corner would lie far outside of it.
        private const float SharpestCorner = 2f;

        /// <summary>The way without its first metres, so that the line starts in front of the player's feet.</summary>
        public static IReadOnlyList<Vector3> Ahead(IReadOnlyList<Vector3> way, float metres)
        {
            for (var i = 1; i < way.Count; i++)
            {
                var length = Vector3.Distance(way[i - 1], way[i]);
                if (length > metres)
                {
                    var rest = new List<Vector3> { Vector3.Lerp(way[i - 1], way[i], metres / length) };
                    rest.AddRange(way.Skip(i));
                    return rest;
                }
                metres -= length;
            }
            return new Vector3[0];
        }

        /// <summary>The way moved to its own right, so that the way out and the way back through one corridor lie side by side.</summary>
        public static IReadOnlyList<Vector3> ToTheRight(IReadOnlyList<Vector3> way, float metres)
        {
            var moved = new Vector3[way.Count];
            for (var i = 0; i < way.Count; i++)
            {
                var before = Right(way, i, -1);
                var after = Right(way, i, 1);
                var side = before ?? after;
                if (side == null)
                {
                    moved[i] = way[i];
                    continue;
                }
                var first = side.Value;
                var middle = first + (after ?? first);
                var reach = metres;
                if (middle.LengthSquared() < 1e-4f)
                {
                    middle = first;
                }
                else
                {
                    middle = Vector3.Normalize(middle);
                    reach *= Math.Min(SharpestCorner, 1 / Math.Max(1e-3f, Vector3.Dot(middle, first)));
                }
                moved[i] = way[i] + (middle * reach);
            }
            return moved;
        }

        /// <summary>The way with points no further apart than a step, for each to be laid on the floor below it.</summary>
        public static IReadOnlyList<Vector3> InSteps(IReadOnlyList<Vector3> way, float step)
        {
            if (step <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(step), step, "A step has a length");
            }
            var points = new List<Vector3>(way.Take(1));
            for (var i = 1; i < way.Count; i++)
            {
                var parts = Math.Max(1, (int)Math.Ceiling((Vector3.Distance(way[i - 1], way[i]) / step) - 1e-3f));
                for (var part = 1; part <= parts; part++)
                {
                    points.Add(Vector3.Lerp(way[i - 1], way[i], (float)part / parts));
                }
            }
            return points;
        }

        /// <summary>What is to the right on the nearest stretch before or after a corner that isn't straight up or down.</summary>
        private static Vector3? Right(IReadOnlyList<Vector3> way, int corner, int towards)
        {
            for (var i = corner; i + towards >= 0 && i + towards < way.Count; i += towards)
            {
                var ahead = (way[i + towards] - way[i]) * towards;
                ahead.Y = 0;
                if (ahead.LengthSquared() > 1e-4f)
                {
                    ahead = Vector3.Normalize(ahead);
                    // The game's forward is +z and its right +x.
                    return new Vector3(ahead.Z, 0, -ahead.X);
                }
            }
            return null;
        }
    }
}
