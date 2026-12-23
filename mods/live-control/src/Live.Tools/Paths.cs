using System.Collections.Generic;
using System.Linq;
using Live.Tools.Thinking;
using UnityEngine;
using UnityEngine.AI;

namespace Live.Tools
{
    /// <summary>Finds ways over the game's own walkable map, around what is dangerous.</summary>
    internal static class Paths
    {
        private const int ViaPlaces = 40;

        public sealed class Route
        {
            public Route(Vector3[] corners, float length, float exposure)
            {
                Corners = corners;
                Length = length;
                Exposure = exposure;
            }

            public Vector3[] Corners { get; }

            public float Length { get; }

            public float Exposure { get; }

            public float Cost => Length + (Exposure * 5);
        }

        /// <summary>The nearest place one can stand, or null when there is none within reach.</summary>
        public static Vector3? Floor(Vector3 near, float reach = 3f)
        {
            // A short reach first: a wide one can take the floor below for the one stood on.
            foreach (var radius in new[] { 0.4f, 1f, reach })
            {
                if (NavMesh.SamplePosition(near, out var hit, Mathf.Min(radius, reach), NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }
            return null;
        }

        /// <summary>The straight way by the walkable map, or null when it doesn't lead all the way.</summary>
        public static Route? Direct(Vector3 from, Vector3 to, List<Danger>? dangers = null)
        {
            var start = Floor(from);
            var end = Floor(to);
            if (start == null || end == null)
            {
                return null;
            }
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(start.Value, end.Value, NavMesh.AllAreas, path) || path.corners.Length == 0)
            {
                return null;
            }
            var arrives = Vector3.Distance(path.corners[path.corners.Length - 1], end.Value) < 1f;
            if (path.status != NavMeshPathStatus.PathComplete && !arrives)
            {
                return null;
            }
            return Measure(path.corners, dangers);
        }

        /// <summary>The way with the least walking and danger together: the direct one, or one through a place that leads around.</summary>
        public static Route? Best(Vector3 from, Vector3 to)
        {
            var dangers = Threats.Around();
            var direct = Direct(from, to, dangers);
            if (direct == null || direct.Exposure <= 0)
            {
                return direct;
            }
            var best = direct;
            var round = RoundManager.Instance;
            var places = Here.Me.isInsideFactory ? round.insideAINodes : round.outsideAINodes;
            if (places == null)
            {
                return best;
            }
            var near = places
                .Where(p => p != null)
                .Select(p => p.transform.position)
                .OrderBy(p => Vector3.Distance(from, p) + Vector3.Distance(p, to))
                .Take(ViaPlaces);
            foreach (var place in near)
            {
                var first = Direct(from, place, dangers);
                if (first == null || first.Cost >= best.Cost)
                {
                    continue;
                }
                var second = Direct(place, to, dangers);
                if (second != null && first.Cost + second.Cost < best.Cost)
                {
                    best = new Route(first.Corners.Concat(second.Corners.Skip(1)).ToArray(), first.Length + second.Length, first.Exposure + second.Exposure);
                }
            }
            return best;
        }

        private static Route Measure(Vector3[] corners, List<Danger>? dangers)
        {
            var points = corners.Select(Threats.Numbers).ToArray();
            return new Route(corners, Way.Length(points), dangers == null ? 0 : Way.Exposure(points, dangers));
        }
    }
}
