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
            var known = Eyes.Last ?? new Known((_, __) => false);
            var doors = Object.FindObjectsByType<DoorLock>(FindObjectsSortMode.None);
            var entrance = Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None).First(e => !e.isEntranceToBuilding && e.entranceId == 0).entrancePoint.position;
            var openings = known.Ground.Openings();
            var pieces = Here.Scrap.Where(i => i.isInFactory && !i.isInShipRoom).ToList();
            return new
            {
                left = pieces.Sum(p => p.scrapValue),
                count = pieces.Count,
                interior = RoundManager.Instance.dungeonGenerator?.Generator?.DungeonFlow?.name,
                floor = FloorArea(),
                seen = known.Ground.Count,
                openings = openings.Count,
                pieces = pieces.OrderByDescending(p => p.scrapValue).Select(p => Tell(p, known, doors, entrance, openings)),
                spikes = Object.FindObjectsByType<SpikeRoofTrap>(FindObjectsSortMode.None).Select(Tell),
                gates = Object.FindObjectsByType<TerminalAccessibleObject>(FindObjectsSortMode.None).Where(g => g.isBigDoor)
                    .Select(g => $"{g.objectCode} at {Place(g.transform.position)} open {g.GetComponent<AnimatedObjectTrigger>().boolValue}, code on {string.Join(", ", g.codeMaterials.Select(m => $"{m.name} {m.bounds.center} size {m.bounds.size}"))}; bodies {string.Join(", ", g.GetComponentsInChildren<Collider>().Select(c => $"{c.name}/{LayerMask.LayerToName(c.gameObject.layer)}{(c.isTrigger ? " trigger" : "")} {c.bounds.center} size {c.bounds.size}"))}"),
                hum = Object.FindObjectsByType<LungProp>(FindObjectsSortMode.None)
                    .Select(l => $"{l.scrapValue} docked {l.isLungDocked} at {l.transform.position} scan {string.Join(", ", l.GetComponentsInChildren<ScanNodeProperties>().Select(n => $"{n.headerText} {n.subText} {n.scrapValue} type {n.nodeType} {n.minRange}-{n.maxRange}"))}; {string.Join(", ", Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.isPlaying && Vector3.Distance(a.transform.position, l.transform.position) < 6).Select(a => $"{a.name} {a.clip?.name} loud {a.volume} up to {a.maxDistance} m {a.rolloffMode} {Vector3.Distance(a.transform.position, l.transform.position):0.0} m off"))}"),
                breakers = Object.FindObjectsByType<BreakerBox>(FindObjectsSortMode.None)
                    .Select(b => $"at {b.transform.position}, power {b.isPowerOn}, levers off {b.leversSwitchedOff} of {b.breakerSwitches.Length}: {string.Join(", ", b.breakerSwitches.Select(s => $"{s.name} {s.transform.position} {s.GetComponent<InteractTrigger>()?.hoverTip}"))}; {string.Join(", ", b.GetComponentsInChildren<InteractTrigger>().Select(t => $"{t.name} {t.transform.position} tip {t.hoverTip} usable {t.interactable} hold {t.holdInteraction}"))}"),
            };
        }

        /// <summary>Where a spike trap stands and what its spikes kill.</summary>
        private static string Tell(SpikeRoofTrap trap)
        {
            var middle = trap.spikeTrapAnimator.transform.position;
            var floor = Paths.Floor(middle, 6);
            var bodies = trap.GetComponentsInChildren<Collider>().Select(c => $"{c.name}/{LayerMask.LayerToName(c.gameObject.layer)}{(c.isTrigger ? " trigger" : "")}{(c.enabled ? "" : " off")} {c.transform.position} box {(c is BoxCollider box ? $"{c.transform.TransformPoint(box.center)} size {Vector3.Scale(box.size, c.transform.lossyScale)}" : "")}");
            return $"at {trap.transform.position}, animator {middle}, floor {floor}, eye {trap.laserEye.position}, {string.Join("; ", bodies)}";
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
                return $"{head}: no way for a person, {(start == null || end == null ? "no floor there" : Break(start.Value, end.Value, doors))}";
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

        /// <summary>Where the monsters' way to a place stops being one for a person: a door, or a crossing.</summary>
        private static string Break(Vector3 start, Vector3 end, DoorLock[] doors)
        {
            var path = new NavMeshPath();
            NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path);
            var corners = path.corners;
            if (path.status != NavMeshPathStatus.PathComplete)
            {
                var last = corners.Length == 0 ? start : corners[corners.Length - 1];
                var door = doors.OrderBy(d => Vector3.Distance(Moves.Middle(d), last)).FirstOrDefault();
                return $"the monsters' way ends at {Place(last)}, {Vector3.Distance(last, end):0} m short, door {(door == null ? "none" : $"{Vector3.Distance(Moves.Middle(door), last):0.0} m locked {door.isLocked}")}";
            }
            var closed = WalkableMap.All().Where(c => !c.crossing.Passable(false)).ToList();
            var breaks = new List<string>();
            for (var i = 1; i < corners.Length; i++)
            {
                foreach (var (crossing, kind) in closed.Where(c => c.crossing.Joins(Eyes.Of(corners[i - 1]), Eyes.Of(corners[i]))).Take(1))
                {
                    breaks.Add($"{Place(corners[i - 1])} to {Place(corners[i])} kind {kind}{(crossing.Tight ? " tight" : "")}, up {crossing.To.Y - crossing.From.Y:0.0}, gap {crossing.Gap:0.0}, barrier {crossing.Barrier:0.0}, flat {Moves.Flat(corners[i], corners[i - 1]):0.0}");
                }
            }
            return breaks.Count == 0 ? $"but the monsters' way is whole, {corners.Length} corners" : string.Join(" & ", breaks);
        }

        [LiveTool("practice_breaks", "Where the building's walkable map falls apart: the places nearest to each other on the main entrance's part and on the rest, and what stands between them.")]
        public static object Breaks()
        {
            var entrance = Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None).First(e => !e.isEntranceToBuilding && e.entranceId == 0).entrancePoint.position;
            var start = Paths.Floor(entrance) ?? throw new ToolException("No floor at the entrance");
            var map = NavMesh.CalculateTriangulation();
            var path = new NavMeshPath();
            var spots = Enumerable.Range(0, map.areas.Length)
                .Select(i => (map.vertices[map.indices[3 * i]] + map.vertices[map.indices[(3 * i) + 1]] + map.vertices[map.indices[(3 * i) + 2]]) / 3)
                .Concat(map.vertices)
                .Where(p => p.y < -80)
                .GroupBy(p => (Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z)))
                .Select(g => g.First())
                .Select(p => (place: p, near: NavMesh.CalculatePath(start, p, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete))
                .ToList();
            var here = spots.Where(s => s.near).Select(s => s.place).ToList();
            var there = spots.Where(s => !s.near).Select(s => s.place).ToList();
            return new
            {
                here = here.Count,
                there = there.Count,
                breaks = there
                    .Select(t => (t, h: here.OrderBy(h => Vector3.Distance(h, t)).First()))
                    .Where(b => Vector3.Distance(b.t, b.h) < 7)
                    .OrderBy(b => Vector3.Distance(b.t, b.h))
                    .GroupBy(b => (Mathf.RoundToInt(b.t.x / 8), Mathf.RoundToInt(b.t.y / 4), Mathf.RoundToInt(b.t.z / 8)))
                    .Select(g => g.First())
                    .Take(12)
                    .Select(b => $"{Place(b.h)} to {Place(b.t)}: {Vector3.Distance(b.h, b.t):0.0} m, up {b.t.y - b.h.y:0.0}, between them {string.Join(", ", Physics.RaycastAll(b.h + (Vector3.up * 1.2f), b.t - b.h, Vector3.Distance(b.h, b.t), ~0, QueryTriggerInteraction.Collide).OrderBy(r => r.distance).Take(5).Select(r => $"{r.collider.transform.parent?.name}/{r.collider.name}/{LayerMask.LayerToName(r.collider.gameObject.layer)}"))}"),
            };
        }

        [LiveTool("practice_stuck", "While a practice day is on: how much of the seen ground the fair player gets to from where it stands, which exits, and where and why that ground ends.")]
        public static object Stuck()
        {
            var known = Eyes.Known;
            var feet = Eyes.Of(Here.Feet);
            var free = known.Ground.From(feet, Here.Me.twoHanded, new List<Danger>());
            var wary = known.Ground.From(feet, Here.Me.twoHanded, Eyes.Dangers());
            var ends = known.Ground.Ends(feet, Here.Me.twoHanded);
            return new
            {
                feet = Here.Feet.ToString("0.00"),
                grounded = Here.Me.thisController.isGrounded,
                seen = known.Ground.Count,
                reached = free.All().Count(),
                stranded = Eyes.Stranded,
                exits = known.Of(Sort.Exit).Select(e => $"{e.Name} at {Tell(e.Place)}: {Metres(free, e.Place)}, with dangers {Metres(wary, e.Place)}"),
                things = known.Things.Where(t => t.Sort != Sort.Scrap && t.Sort != Sort.Exit).Select(t => $"{t.Sort} {t.Name} at {Tell(t.Place)} doing {t.Doing}, {Time.time - t.At:0} s ago{(known.GivenUp(t.Id) ? ", given up" : "")}"),
                openings = known.Ground.Openings().OrderBy(o => System.Numerics.Vector3.Distance(o.place, feet)).Take(12).Select(o => $"{Tell(o.place)} wide {o.size}{(o.stairs ? " stairs" : "")}: {Metres(wary, o.place)}"),
                ends = ends.OrderBy(e => System.Numerics.Vector3.Distance(e.from, feet)).Take(12).Select(e => $"{Tell(e.from)} to {Tell(e.to)}{(e.shut ? " walked against" : "")}"),
                endsShut = ends.Count(e => e.shut),
                endsInAll = ends.Count,
                looks = known.Ground.Beyond(feet, 4).Where(b => free.To(b) != null).OrderBy(b => System.Numerics.Vector3.Distance(b, feet)).Take(9).Select(Look).ToList(),
                drawn = known.Ground.Drawn(feet, Here.Me.twoHanded, 9),
                crossings = WalkableMap.All().Select(c => c.crossing)
                    .Where(c => System.Numerics.Vector3.Distance(c.From, feet) < 8 || System.Numerics.Vector3.Distance(c.To, feet) < 8)
                    .Select(c => $"{Tell(c.From)} to {Tell(c.To)}{(c.Ladder ? " ladder" : "")} passable {c.Passable(Here.Me.twoHanded)} gap {c.Gap:0.0} barrier {c.Barrier:0.0}, from seen {known.Ground.Has(c.From)} reached {free.To(c.From) != null}, to seen {known.Ground.Has(c.To)}, pit {Moves.OverAPit(Eyes.Of(c.From), Eyes.Of(c.To))}"),
            };

            static string Tell(System.Numerics.Vector3 at)
            {
                return $"{at.X:0.0},{at.Y:0.0},{at.Z:0.0}";
            }

            static string Metres(KnownGround.Distances ground, System.Numerics.Vector3 to)
            {
                return ground.To(to) is float metres ? $"{metres:0} m" : "no way";
            }
        }

        /// <summary>What a look from the player's eye to a spot past the end of seen ground meets, and the walkable ground nearest to the spot.</summary>
        private static string Look(System.Numerics.Vector3 beyond)
        {
            var spot = Eyes.Of(beyond);
            var eye = Here.Me.gameplayCamera.transform.position;
            var hits = new[] { 0, -KnownGround.Step }
                .Select(down => Eyes.Meets(new Ray(eye, spot + (Vector3.up * down) - eye), Vector3.Distance(eye, spot) + 1.4f, out var h)
                    ? $"{h.collider.transform.parent?.name}/{h.collider.name}/{LayerMask.LayerToName(h.collider.gameObject.layer)} {h.distance:0.0} m at {h.point.ToString("0.0")} up {h.normal.y:0.0} ground {(NavMesh.SamplePosition(h.point, out var under, 2f, NavMesh.AllAreas) ? $"{Vector3.Distance(under.position, h.point):0.00}, seen {Eyes.Known.Ground.Has(Eyes.Of(under.position))}" : "none")}"
                    : "nothing");
            var ground = NavMesh.SamplePosition(spot, out var near, 2f, NavMesh.AllAreas) ? $"{near.position.ToString("0.0")} kind {near.mask:X}" : "none";
            return $"{spot.ToString("0.0")} ground {ground}, looks {Vector3.Distance(eye, spot):0.0} m: {string.Join("; ", hits)}";
        }

        /// <summary>The square metres of the building's floor, by the kind of ground.</summary>
        private static string FloorArea()
        {
            var map = NavMesh.CalculateTriangulation();
            return string.Join(", ", Enumerable.Range(0, map.areas.Length)
                .Select(i => (kind: map.areas[i], a: map.vertices[map.indices[3 * i]], b: map.vertices[map.indices[(3 * i) + 1]], c: map.vertices[map.indices[(3 * i) + 2]]))
                .Where(t => t.a.y < -80)
                .GroupBy(t => t.kind)
                .Select(g => $"kind {g.Key} {g.Sum(t => Vector3.Cross(t.b - t.a, t.c - t.a).magnitude / 2):0}"));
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
