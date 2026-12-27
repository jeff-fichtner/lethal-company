using System;
using System.Linq;
using Live.Protocol;
using UnityEngine;
using UnityEngine.AI;

namespace Live.Tools
{
    public static class WayTools
    {
        [LiveTool("way", "What the walkable map says about getting from one place (the player's when left out) to another: complete or where it ends, its length and corners.")]
        public static object Way(float[] to, float[]? from = null, int corners = 12, float reach = 3, [Arg("Kinds of ground to leave out, by name")] string[]? without = null)
        {
            var start = from == null ? Here.Feet : new Vector3(from[0], from[1], from[2]);
            var goal = new Vector3(to[0], to[1], to[2]);
            var a = Paths.Floor(start, reach);
            var b = Paths.Floor(goal, reach);
            if (a == null || b == null)
            {
                return new { problem = a == null ? "the start is off the map" : "the goal is off the map" };
            }
            var path = new NavMeshPath();
            var kinds = NavMesh.AllAreas;
            foreach (var name in without ?? new string[0])
            {
                var kind = NavMesh.GetAreaFromName(name);
                if (kind < 0)
                {
                    throw new ToolException($"There is no kind of ground named {name}");
                }
                kinds &= ~(1 << kind);
            }
            NavMesh.CalculatePath(a.Value, b.Value, kinds, path);
            var length = 0f;
            for (var i = 1; i < path.corners.Length; i++)
            {
                length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            }
            return new
            {
                status = path.status.ToString(),
                start = StateTools.Round(a.Value),
                goal = StateTools.Round(b.Value),
                length,
                count = path.corners.Length,
                last = path.corners.Length > 0 ? StateTools.Round(path.corners[path.corners.Length - 1]) : null,
                corners = path.corners.Take(corners).Select(c => string.Join(",", StateTools.Round(c))),
            };
        }

        [LiveTool("person_way", "The way a person can take from one place (the player's when left out) to another: past the jumps up that only monsters make, and past ladders when both hands are full. Its length and corners, and how many milliseconds the search took.")]
        public static object PersonWay(float[] to, float[]? from = null, bool? bothHands = null)
        {
            var a = Paths.Floor(from == null ? Here.Feet : new Vector3(from[0], from[1], from[2]));
            var b = Paths.Floor(new Vector3(to[0], to[1], to[2]));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var way = a == null || b == null ? null : WalkableMap.Way(a.Value, b.Value, bothHands ?? Here.Me.twoHanded);
            var ms = Math.Round(watch.Elapsed.TotalMilliseconds, 1);
            return new { leads = way != null, ms, length = way == null ? 0 : Thinking.Way.Length(way.Select(Threats.Numbers).ToArray()), corners = way?.Select(c => string.Join(",", StateTools.Round(c))) };
        }

        [LiveTool("links", "The jumps, drops and ladders that join pieces of the walkable map, nearest first, each direction by itself: from, to, whether it is a ladder, how wide the gap in the ground and how high the barrier is, and whether a person gets over it with a free hand and with both hands full.")]
        public static object Links(float within = 60)
        {
            return WalkableMap.All()
                .Select(c => (link: c.crossing, c.kind, far: Mathf.Min(Vector3.Distance(WalkableMap.Of(c.crossing.From), Here.Feet), Vector3.Distance(WalkableMap.Of(c.crossing.To), Here.Feet))))
                .Where(l => l.far < within)
                .OrderBy(l => l.far)
                .Select(l => new { from = StateTools.Round(WalkableMap.Of(l.link.From)), to = StateTools.Round(WalkableMap.Of(l.link.To)), l.kind, l.link.Ladder, gap = Math.Round(l.link.Gap, 1), barrier = float.IsInfinity(l.link.Barrier) ? "none gets over" : l.link.Barrier.ToString("0.0"), freeHand = l.link.Passable(false), bothHands = l.link.Passable(true) });
        }

        [LiveTool("feel_around", "For each direction from the player: how far one can walk before a wall, and how deep the ground drops 1.5 m out.")]
        public static object FeelAround(int directions = 16, float far = 6)
        {
            var feet = Here.Feet;
            var mask = Here.Round.collidersAndRoomMaskAndDefault;
            return Enumerable.Range(0, directions).Select(i =>
            {
                var angle = i * 360f / directions;
                var ahead = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                var blocked = Physics.CapsuleCast(feet + (Vector3.up * 0.8f), feet + (Vector3.up * 2f), 0.35f, ahead, out var hit, far, mask, QueryTriggerInteraction.Ignore);
                var drop = Physics.Raycast(feet + (ahead * 1.5f) + (Vector3.up * 1.2f), Vector3.down, out var ground, 40, mask, QueryTriggerInteraction.Ignore) ? ground.distance - 1.2f : 99;
                return new { angle, x = ahead.x, z = ahead.z, free = blocked ? hit.distance : far, by = blocked ? hit.collider.name : null, height = blocked ? hit.collider.bounds.max.y - feet.y : 0, drop };
            });
        }
    }
}
