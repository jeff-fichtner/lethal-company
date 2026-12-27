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

        [LiveTool("links", "Where the walkable map goes on over a jump, a drop or a ladder: from, to, both ways or one, and how much higher the end is.")]
        public static object Links(float within = 60)
        {
            return Object.FindObjectsByType<OffMeshLink>(FindObjectsSortMode.None)
                .Where(l => l.activated && l.startTransform != null && l.endTransform != null)
                .Select(l => (kind: "OffMeshLink", l.name, from: l.startTransform.position, to: l.endTransform.position, both: l.biDirectional, l.area))
                .Concat(Object.FindObjectsByType<Unity.AI.Navigation.NavMeshLink>(FindObjectsSortMode.None)
                    .Select(l => (kind: "NavMeshLink", l.name, from: l.transform.TransformPoint(l.startPoint), to: l.transform.TransformPoint(l.endPoint), both: l.bidirectional, l.area)))
                .Select(l => (link: l, far: Mathf.Min(Vector3.Distance(l.from, Here.Feet), Vector3.Distance(l.to, Here.Feet))))
                .Where(l => l.far < within)
                .OrderBy(l => l.far)
                .Select(l => new { l.link.kind, l.link.name, from = StateTools.Round(l.link.from), to = StateTools.Round(l.link.to), l.link.both, l.link.area, up = l.link.to.y - l.link.from.y });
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
