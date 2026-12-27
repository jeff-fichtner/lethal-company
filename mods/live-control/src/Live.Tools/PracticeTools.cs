using System.Collections.Generic;
using System.Linq;
using Live.Protocol;
using Live.Tools.Fair;
using Live.Tools.Thinking;
using UnityEngine;
using UnityEngine.AI;

namespace Live.Tools
{
    /// <summary>What went past a fair player on a practice day. It reads the whole building, so a counted game shuts it.</summary>
    public static class PracticeTools
    {
        [LiveTool("practice_missed", "After a practice day, before the ship leaves: every piece of scrap in the building, whether the fair player knew it, and where the way there from the main entrance leaves the ground it had seen.")]
        public static object Missed()
        {
            var known = Eyes.Last ?? throw new ToolException("No fair day was played yet");
            var doors = Object.FindObjectsByType<DoorLock>(FindObjectsSortMode.None);
            var entrance = Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None).First(e => !e.isEntranceToBuilding && e.entranceId == 0).entrancePoint.position;
            var openings = known.Ground.Openings();
            var pieces = Here.Scrap.Where(i => i.isInFactory && !i.isInShipRoom).ToList();
            return new
            {
                left = pieces.Sum(p => p.scrapValue),
                count = pieces.Count,
                interior = RoundManager.Instance.dungeonGenerator?.Generator?.DungeonFlow?.name,
                seen = known.Ground.Count,
                openings = openings.Count,
                pieces = pieces.OrderByDescending(p => p.scrapValue).Select(p => Tell(p, known, doors, entrance, openings)),
            };
        }

        private static string Tell(GrabbableObject piece, Known known, DoorLock[] doors, Vector3 entrance, List<(System.Numerics.Vector3 place, int size, bool stairs)> openings)
        {
            var at = piece.transform.position;
            var head = $"{piece.itemProperties.itemName} {piece.scrapValue}{(piece.itemProperties.twoHanded ? " two-handed" : "")} at {Place(at)}{(known.Find(piece.GetInstanceID()) != null ? " KNOWN" : "")}{(known.GivenUp(piece.GetInstanceID()) ? " given up" : "")}";
            var start = Paths.Floor(entrance);
            var end = Paths.Floor(at, 4);
            var way = start == null || end == null ? null : WalkableMap.Way(start.Value, end.Value, false);
            if (way == null)
            {
                return $"{head}: no way for a person";
            }
            var metres = way.Skip(1).Select((c, i) => Vector3.Distance(way[i], c)).Sum();
            for (var i = 0; i < way.Count - 1; i++)
            {
                var steps = Mathf.CeilToInt(Vector3.Distance(way[i], way[i + 1]) / 0.5f);
                for (var s = 0; s <= steps; s++)
                {
                    var spot = Vector3.Lerp(way[i], way[i + 1], s / (float)Mathf.Max(1, steps));
                    if (known.Ground.Has(Eyes.Of(spot)) || Near(spot, 1.6f))
                    {
                        continue;
                    }
                    var door = doors.OrderBy(d => Vector3.Distance(Moves.Middle(d), spot)).FirstOrDefault();
                    var beside = door == null ? 99 : Vector3.Distance(Moves.Middle(door), spot);
                    var opening = openings.Select(o => Vector3.Distance(Eyes.Of(o.place), spot)).DefaultIfEmpty(99).Min();
                    return $"{head}: {metres:0} m in, seen up to {Place(spot)}, door {beside:0.0} m{(beside < 3 ? $" locked {door!.isLocked}" : "")}, opening {opening:0.0} m, step {way[i + 1].y - way[i].y:0.0}, {Floor(spot)}";
                }
            }
            return $"{head}: {metres:0} m in, all the way seen";

            bool Near(Vector3 spot, float within)
            {
                return NavMesh.SamplePosition(spot, out var hit, within, NavMesh.AllAreas) && known.Ground.Has(Eyes.Of(hit.position));
            }
        }

        /// <summary>What the floor at a spot is made of, and its kind on the walkable map.</summary>
        private static string Floor(Vector3 spot)
        {
            var hits = Physics.RaycastAll(spot + (Vector3.up * 1.5f), Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => h.distance)
                .Take(4)
                .Select(h => $"{h.collider.name}/{LayerMask.LayerToName(h.collider.gameObject.layer)} at {1.5f - h.distance:0.00} up {h.normal.y:0.0}");
            var area = NavMesh.SamplePosition(spot, out var hit, 1f, NavMesh.AllAreas) ? hit.mask : 0;
            return $"floor [{string.Join("; ", hits)}] area {area:X}";
        }

        private static string Place(Vector3 at)
        {
            return $"{at.x:0},{at.y:0},{at.z:0}";
        }
    }
}
