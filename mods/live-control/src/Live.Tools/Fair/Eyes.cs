using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Live.Protocol;
using Live.Tools.Thinking;
using UnityEngine;
using UnityEngine.AI;
using Numbers = System.Numerics.Vector3;
using Object = UnityEngine.Object;

namespace Live.Tools.Fair
{
    /// <summary>
    /// The player's eyes and ears: the only place where a fair player meets the whole game. What it reads goes through
    /// <see cref="Known"/>, which keeps what is in view, on the scan or within hearing, and everything else asks that.
    /// </summary>
    internal static class Eyes
    {
        private const float LooksEvery = 0.12f;
        private const float ReadsEvery = 1f;
        private const float ScansEvery = 1.2f;
        private const int Rays = 180;
        private const int NearRays = 16;
        private const int EdgeRays = 260;
        private const float EdgesEvery = 0.5f;
        private const float EdgesWithin = 26f;
        // Firing, a turret sweeps this many degrees past where it turns to. Only walls stop its bullets, not rails or machines.
        private const float FiresBeside = 18f;
        private const float BigStep = 2.4f;
        private const float Flat = 0.6f;
        private const float Farthest = 45f;
        private const float Torch = 22f;
        private const float Across = 85f;
        private const float HalfView = 40f;

        // As far as one makes things out outside in fog or in the evening, and the part of the day from which it is one.
        private const float InTheMurk = 25f;
        private const float Dusk = 0.7f;

        // The layer the game puts a monster's body on to hide it.
        private const int HiddenLayer = 23;

        // The height at which a look goes on over the floor, and as deep as it is followed.
        private const float Chest = 1.4f;

        // Past the end of seen floor it goes on level, down a stair or up one.
        private static readonly float[] Rises = { 0, 0, 0, -KnownGround.Step, -KnownGround.Step, KnownGround.Step };
        private const float Passage = 12f;
        private const float Roomwide = 12f;

        // The part of a sound's own reach within which a person tells what it is.
        private const float Clearly = 0.5f;

        private static readonly FieldInfo Screen = typeof(HUDManager).GetField("scanNodes", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ToolException("The game has no scanNodes any more");

        private static readonly FieldInfo DoorIsOpen = typeof(DoorLock).GetField("isDoorOpened", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ToolException("The game has no isDoorOpened any more");

        // Not Unity's, which the game draws from.
        private static readonly System.Random Dice = new System.Random();

        // Further apart than this, only a straight way counts as a step.
        private const float Around = 2.4f;

        private static readonly NavMeshPath Short = new NavMeshPath();

        private static Known? _inside;
        private static Known? _outside;
        private static HashSet<int> _highDoors = new HashSet<int>();
        private static readonly Dictionary<Crossing, bool> _risky = new Dictionary<Crossing, bool>();
        private static List<Numbers> _edges = new List<Numbers>();
        private static float _edged;
        private static float _looked;
        private static float _read;
        private static float _scanned;
        private static GrabbableObject[] _items = new GrabbableObject[0];
        private static DoorLock[] _doors = new DoorLock[0];
        private static EntranceTeleport[] _exits = new EntranceTeleport[0];
        private static MineshaftElevatorController? _lift;
        private static TerminalAccessibleObject[] _gates = new TerminalAccessibleObject[0];
        private static Light[] _lights = new Light[0];
        private static readonly Dictionary<Turret, Func<Numbers, bool>> _turrets = new Dictionary<Turret, Func<Numbers, bool>>();
        private static List<(string kind, Vector3 at, int id)> _traps = new List<(string, Vector3, int)>();

        /// <summary>In the elevator's cabin: the ground moves, and is no way.</summary>
        public static bool Riding { get; set; }

        /// <summary>A fair day is on: ways and dangers come from what is known.</summary>
        public static bool Open => _inside != null;

        /// <summary>In the building every way leads over seen ground. Outside, the moon's ground is the same every day.</summary>
        public static bool Leads => Open && Here.Me.isInsideFactory;

        public static Known Known => (Here.Me.isInsideFactory ? _inside : _outside) ?? throw new ToolException("No fair day is on");

        public static Known Inside => _inside ?? throw new ToolException("No fair day is on");

        /// <summary>Another day: nothing is known of its building.</summary>
        public static void Begin()
        {
            _highDoors = new HashSet<int>(HighDoors());
            _inside = new Known(Steps);
            _outside = new Known(Steps);
            _read = 0;
            _edged = 0;
            _edges.Clear();
            _risky.Clear();
            _turrets.Clear();
            Riding = false;
            Stranded = false;
        }

        /// <summary>What was known at the end of the last day, for looking at a practice day afterwards.</summary>
        internal static Known? Last
        {
            get => _inside ?? _last;
            private set => _last = value;
        }

        private static Known? _last;

        public static void End()
        {
            Last = _inside;
            _inside = null;
            _outside = null;
        }

        /// <summary>Works out anew which jumps, drops and ladders it takes from where it stands: what it decides next goes by them.</summary>
        public static void Weigh()
        {
            Cross(Known);
        }

        /// <summary>Whether the floor goes on for a few steps towards a place, in a straight line.</summary>
        public static bool Goes(Vector3 from, Vector3 towards, float metres)
        {
            return NavMesh.SamplePosition(from, out var a, 0.6f, Ground)
                && Moves.Flat(a.position, from) < 0.15f
                && !NavMesh.Raycast(a.position, Vector3.MoveTowards(a.position, towards, metres), out _, Ground);
        }

        /// <summary>The floor nearest to the feet: an edge can be stood on that is no floor any more.</summary>
        public static Vector3? Footing(Vector3 feet)
        {
            return NavMesh.SamplePosition(feet, out var hit, 1f, Ground) ? hit.position : (Vector3?)null;
        }

        public static Vector3[]? Way(Vector3 from, Vector3 to)
        {
            var known = Known;
            Cross(known);
            return known.Ground.Way(Of(from), Of(to), Here.Me.twoHanded, Dangers())?.Select(Of).ToArray();
        }

        /// <summary>
        /// Which jumps and drops it takes: none that it can't come back over, as long as it knows a way out without them.
        /// Where it is stranded, one that may go wrong beats waiting for the night.
        /// </summary>
        private static void Cross(Known known)
        {
            var all = WalkableMap.All().Select(c => c.crossing).ToList();
            known.Ground.Cross(all.Where(c => c.Ladder || (c.From.Y - c.To.Y < Crossing.Leap && !Risky(c))));
            if (known.Of(Sort.Exit).Any() && !Leaves(known))
            {
                known.Ground.Cross(all.Where(c => c.Ladder || !Risky(c)));
                if (Stranded && !Leaves(known))
                {
                    known.Ground.Cross(all, bold: true);
                }
            }
        }

        private static bool Leaves(Known known)
        {
            var ground = known.Ground.From(Of(Here.Feet), Here.Me.twoHanded, new List<Danger>());
            return known.Of(Sort.Exit).Any(e => ground.To(e.Place) != null) || known.Of(Sort.Lift).Any(l => ground.To(l.Place) != null);
        }

        /// <summary>It has looked everywhere it can get to and found no way out.</summary>
        public static bool Stranded { get; set; }

        private static bool Risky(Crossing crossing)
        {
            if (!_risky.TryGetValue(crossing, out var risky))
            {
                _risky[crossing] = risky = Moves.OverAPit(Of(crossing.From), Of(crossing.To));
            }
            return risky;
        }

        /// <summary>Walked against something that no look had shown: that way is closed from now on.</summary>
        public static void Stopped(Vector3 at, Vector3 towards)
        {
            if (Leads)
            {
                Known.Ground.Shut(Of(at), Of(towards));
            }
        }

        public static List<Danger> Dangers()
        {
            return Explorer.Dangers(Known, Time.time);
        }

        /// <summary>The piece in the game behind a known one; null once it is gone.</summary>
        public static GrabbableObject? Piece(int id)
        {
            return Known.Find(id) == null ? null : _items.FirstOrDefault(i => i != null && i.GetInstanceID() == id);
        }

        public static DoorLock? Door(int id)
        {
            return Known.Find(id) == null ? null : _doors.FirstOrDefault(d => d != null && d.GetInstanceID() == id);
        }

        /// <summary>The building's doors on the player's side: outside, a moon's doors are common knowledge; inside, those noticed.</summary>
        public static List<EntranceTeleport> Entrances()
        {
            return Moves.Doors().Where(d => Here.Me.isInsideFactory ? Known.Find(d.entranceId + 1) != null : !_highDoors.Contains(d.entranceId)).ToList();
        }

        /// <summary>
        /// The doors outside that no way joins to the ship, as anyone knows who has been to the moon: on Assurance the fire
        /// exit is a platform high above the ground. Nobody goes in there, nor out.
        /// </summary>
        private static IEnumerable<int> HighDoors()
        {
            var ship = Here.Round.middleOfShipNode.position;
            return Here.Me.isInsideFactory || !Here.Landed
                ? _highDoors.ToList()
                : Moves.Doors()
                    .Where(d => d.entranceId > 0 && !(Paths.Floor(d.entrancePoint.position) is Vector3 floor && WalkableMap.Way(ship, floor, bothHands: false) != null && WalkableMap.Way(floor, ship, bothHands: true) != null))
                    .Select(d => d.entranceId);
        }

        /// <summary>A part of the ship, or what stands open on the way to it: the charger, the drop ship, the Company's desk.</summary>
        public static T? Fixture<T>() where T : Component
        {
            return Object.FindObjectOfType<T>();
        }

        public static InteractTrigger? Ladder(float within)
        {
            return Near(t => t.isLadder, within);
        }


        /// <summary>A trigger one stands before, by the words that show when looking at it.</summary>
        public static InteractTrigger? Trigger(string words, float within)
        {
            return Near(t => t.hoverTip != null && t.hoverTip.IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0, within);
        }

        private static InteractTrigger? Near(Func<InteractTrigger, bool> isIt, float within)
        {
            return Object.FindObjectsByType<InteractTrigger>(FindObjectsSortMode.None)
                .Where(t => isIt(t) && Vector3.Distance(t.transform.position, Here.Feet) < within)
                .OrderBy(t => Vector3.Distance(t.transform.position, Here.Feet))
                .FirstOrDefault();
        }

        /// <summary>Tools lying about in the open, within a few steps of a place.</summary>
        public static List<GrabbableObject> Tools(Vector3 near, float within)
        {
            return Object.FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None)
                .Where(i => !i.itemProperties.isScrap && !i.isHeld && !i.deactivated && (i is FlashlightItem || i is Shovel) && Vector3.Distance(i.transform.position, near) < within)
                .OrderBy(i => Vector3.Distance(i.transform.position, Here.Feet))
                .ToList();
        }

        /// <summary>The gates seen shut.</summary>
        public static List<Thing> Gates()
        {
            return Inside.Of(Sort.Gate).Where(g => g.Doing == 0).ToList();
        }

        /// <summary>The elevator, once noticed.</summary>
        public static Lift? Elevator(int id)
        {
            return _lift == null || Known.Find(id) == null ? null : new Lift(_lift);
        }

        /// <summary>Once a frame.</summary>
        public static void Tick()
        {
            if (!Open || Time.time < _looked + LooksEvery || StartOfRound.Instance == null || !Here.Alive)
            {
                return;
            }
            _looked = Time.time;
            if (Time.time > _read + ReadsEvery)
            {
                _read = Time.time;
                Read();
            }
            var me = Here.Me;
            var known = Known;
            var camera = me.gameplayCamera.transform;
            var sight = new Sight(Of(camera.position), Of(camera.forward), Across);
            if (me.isInsideFactory)
            {
                LookAtTheGround(known, camera);
            }
            known.Look(sight, Shown(me.isInsideFactory), Time.time, Lit, Clear);
            Listen(known, me.isInsideFactory);
            if (me.isInsideFactory)
            {
                Aimed(known);
            }
            Scan(known);
        }

        private static void Read()
        {
            _items = Object.FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None);
            _doors = Object.FindObjectsByType<DoorLock>(FindObjectsSortMode.None);
            _exits = Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None);
            _lift = Object.FindObjectOfType<MineshaftElevatorController>();
            _gates = Object.FindObjectsByType<TerminalAccessibleObject>(FindObjectsSortMode.None).Where(g => g.isBigDoor).ToArray();
            _lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.intensity > 0.1f && l.type != LightType.Directional).ToArray();
            _traps = StateTools.Hazards().Where(h => h.kind != "turret").Select(h => (h.kind, h.at, h.at.GetHashCode())).ToList();
            foreach (var turret in Object.FindObjectsByType<Turret>(FindObjectsSortMode.None).Where(t => !_turrets.ContainsKey(t)))
            {
                _turrets[turret] = Fire(turret);
            }
        }

        /// <summary>A turret stands still and turns in its arc: whoever has seen it sees where it can shoot.</summary>
        private static Func<Numbers, bool> Fire(Turret turret)
        {
            var known = new Dictionary<(int, int, int), bool>();
            var eye = turret.centerPoint.position;
            var ahead = Vector3.ProjectOnPlane(turret.forwardFacingPos.forward, Vector3.up);
            return place =>
            {
                var key = (Mathf.RoundToInt(place.X * 2), Mathf.RoundToInt(place.Y), Mathf.RoundToInt(place.Z * 2));
                if (!known.TryGetValue(key, out var covered))
                {
                    var to = Of(place) + (Vector3.up * 1.2f);
                    covered = Vector3.Angle(Vector3.ProjectOnPlane(to - eye, Vector3.up), ahead) < turret.rotationRange + FiresBeside
                        && !Physics.Linecast(eye, to, LayerMask.GetMask("Room", "Colliders"), QueryTriggerInteraction.Ignore);
                    known[key] = covered;
                }
                return covered;
            };
        }

        /// <summary>One it aims at hears it beep and sees its light.</summary>
        private static void Aimed(Known known)
        {
            foreach (var turret in _turrets.Where(t => t.Key != null && t.Key.turretMode != TurretMode.Detection && Vector3.Distance(t.Key.centerPoint.position, Here.Feet) < 30 && t.Value(Of(Here.Feet))))
            {
                known.Marked(Gun(turret.Key, turret.Value), Time.time);
            }
        }

        private static Thing Gun(Turret turret, Func<Numbers, bool> covers)
        {
            return new Thing(turret.GetInstanceID(), Sort.Trap, "turret", Of(turret.centerPoint.position), 25) { Doing = (int)turret.turretMode, Covers = covers };
        }

        private static void LookAtTheGround(Known known, Transform camera)
        {
            // Beside the walkable map one stands, but no way starts there.
            if (!Riding && Here.Me.thisController.isGrounded && NavMesh.SamplePosition(Here.Feet, out var under, 1.5f, Ground))
            {
                known.Ground.Stand(Of(under.position));
            }
            var view = Here.Me.gameplayCamera;
            for (var i = 0; i < Rays; i++)
            {
                // More of them downwards, where the ground is.
                var across = (float)Dice.NextDouble();
                var up = Mathf.Pow((float)Dice.NextDouble(), 1.4f);
                Touch(known, view.ViewportPointToRay(new Vector3(across, up, 0)), Farthest);
            }
            // Where seen floor ends, the eye goes on along it.
            if (Time.time > _edged + EdgesEvery)
            {
                _edged = Time.time;
                _edges = known.Ground.Beyond(Of(Here.Feet), EdgesWithin);
            }
            for (var i = 0; i < EdgeRays && _edges.Count > 0; i++)
            {
                var level = Of(_edges[Dice.Next(_edges.Count)]);
                var spot = level + (Vector3.up * Rises[Dice.Next(Rises.Length)]);
                var way = spot - camera.position;
                var shown = view.WorldToViewportPoint(spot);
                if (shown.z > 0 && shown.x > 0 && shown.x < 1 && shown.y > 0 && shown.y < 1)
                {
                    Touch(known, new Ray(camera.position, way), way.magnitude + 0.6f);
                    if (i % 4 == 0)
                    {
                        Beyond(known, camera.position, level);
                    }
                }
            }
            // The floor one stands on, a big step around: one knows it without looking down.
            for (var i = 0; i < NearRays; i++)
            {
                var angle = (float)Dice.NextDouble() * Mathf.PI * 2;
                var far = (float)Dice.NextDouble() * BigStep;
                var spot = Here.Feet + new Vector3(Mathf.Cos(angle) * far, i % 2 == 0 ? 0 : -far, Mathf.Sin(angle) * far);
                Touch(known, new Ray(camera.position, spot - camera.position), 5.5f);
            }
        }

        /// <summary>Takes in how deep it goes on past the end of seen floor, over the floor at the height of a chest.</summary>
        private static void Beyond(Known known, Vector3 eye, Vector3 spot)
        {
            var way = spot + (Vector3.up * Chest) - eye;
            var far = way.magnitude;
            if (far > Torch || (far > Sight.InTheDark && !Lit(Of(spot))))
            {
                return;
            }
            var ends = Physics.Raycast(eye, way, out var hit, far + Passage, Blocks, QueryTriggerInteraction.Ignore) ? hit.distance : far + Passage;
            if (ends > far)
            {
                known.Ground.Into(Of(spot), ends - far);
            }
        }

        /// <summary>How many ends of seen floor lie open to the eye in one direction, within a room's width: none, and there is nothing to look for there.</summary>
        public static int Unseen(Quaternion ahead)
        {
            var eye = Here.Me.gameplayCamera.transform.position;
            var forward = ahead * Vector3.forward;
            return Known.Ground.Beyond(Of(Here.Feet), Roomwide)
                .Select(Of)
                .Count(s => Vector3.Angle(Vector3.ProjectOnPlane(s - eye, Vector3.up), forward) < HalfView && !Physics.Linecast(eye, s + (Vector3.up * 0.3f), Blocks, QueryTriggerInteraction.Ignore));
        }

        /// <summary>What a look meets first. Rails are looked through, a walkway's floor is met.</summary>
        internal static bool Meets(Ray ray, float reach, out RaycastHit hit)
        {
            var solid = Physics.Raycast(ray, out hit, reach, Blocks, QueryTriggerInteraction.Ignore);
            if (Physics.Raycast(ray, out var deck, solid ? hit.distance : reach, Rails, QueryTriggerInteraction.Ignore) && deck.normal.y > Flat)
            {
                hit = deck;
                solid = true;
            }
            return solid;
        }

        /// <summary>Takes in the ground a look meets.</summary>
        private static void Touch(Known known, Ray ray, float reach)
        {
            if (!Meets(ray, reach, out var hit) || hit.normal.y < Flat || (hit.distance > Sight.InTheDark && !Lit(Of(hit.point))))
            {
                return;
            }
            if (NavMesh.SamplePosition(hit.point, out var floor, 0.5f, Ground))
            {
                known.Ground.Add(Of(floor.position));
            }
        }

        private static IEnumerable<Thing> Shown(bool inside)
        {
            foreach (var item in _items)
            {
                if (item != null && Lies(item, inside))
                {
                    yield return Scrap(item);
                }
            }
            foreach (var enemy in Here.Enemies)
            {
                if (enemy.isOutside != inside && Drawn(enemy))
                {
                    yield return Monster(enemy);
                }
            }
            if (!inside)
            {
                yield break;
            }
            foreach (var (kind, at, id) in _traps)
            {
                yield return new Thing(id, Sort.Trap, kind, Of(at + (Vector3.up * 0.15f)), kind == "mine" ? 10 : 20);
            }
            foreach (var turret in _turrets)
            {
                if (turret.Key != null)
                {
                    yield return Gun(turret.Key, turret.Value);
                }
            }
            foreach (var door in _doors)
            {
                if (door != null)
                {
                    yield return new Thing(door.GetInstanceID(), Sort.Door, "door", Of(Moves.Middle(door)), 25) { Doing = (bool)DoorIsOpen.GetValue(door) ? 1 : 0 };
                }
            }
            foreach (var gate in _gates)
            {
                if (gate != null)
                {
                    // One reads the code from about across a room.
                    yield return new Thing(gate.GetInstanceID(), Sort.Gate, gate.objectCode, Of(gate.transform.position + (Vector3.up * 3.6f)), 14) { Doing = gate.GetComponent<AnimatedObjectTrigger>().boolValue ? 1 : 0 };
                }
            }
            foreach (var exit in _exits)
            {
                if (exit != null && !exit.isEntranceToBuilding && !_highDoors.Contains(exit.entranceId))
                {
                    yield return Exit(exit);
                }
            }
            if (_lift != null)
            {
                yield return new Thing(_lift.GetInstanceID(), Sort.Lift, "elevator", Of(_lift.elevatorInsidePoint.position + Vector3.up), 25);
            }
        }

        /// <summary>The door one has just come through, behind one's back.</summary>
        public static void CameThrough(int entrance)
        {
            Read();
            var exit = _exits.FirstOrDefault(e => !e.isEntranceToBuilding && e.entranceId == entrance);
            if (exit != null)
            {
                var place = Exit(exit);
                Inside.Look(new Sight(place.Place, Numbers.UnitX, 360), new[] { place }, Time.time, _ => true, (_, __) => true);
            }
        }

        private static bool Lies(GrabbableObject item, bool inside)
        {
            return (item.itemProperties.isScrap || (inside && (item is FlashlightItem || item is Shovel))) && !item.isHeld && !item.deactivated && !item.isInShipRoom && item.isInFactory == inside;
        }

        /// <summary>What was in the hands a moment ago and lies on the floor now.</summary>
        /// <param name="worth">What a scan told of each, or null.</param>
        public static void Fell(IEnumerable<GrabbableObject> items, Func<GrabbableObject, int?> worth)
        {
            foreach (var item in items.Where(i => i != null && Lies(i, Here.Me.isInsideFactory)))
            {
                Known.Marked(Scrap(item), Time.time);
                Known.Scanned(item.GetInstanceID(), worth(item) ?? 0);
            }
        }

        private static Thing Scrap(GrabbableObject item)
        {
            return new Thing(item.GetInstanceID(), Sort.Scrap, item.itemProperties.itemName, Of(item.transform.position + (Vector3.up * 0.1f)), 16) { TwoHanded = item.itemProperties.twoHanded };
        }

        private static Thing Exit(EntranceTeleport exit)
        {
            return new Thing(exit.entranceId + 1, Sort.Exit, $"exit {exit.entranceId}", Of(exit.entrancePoint.position + (Vector3.up * 0.5f)), 25);
        }

        /// <summary>Whether a monster is there for the eye: the Girl shows herself at times only, and an Earth Leviathan mostly lies in the ground.</summary>
        private static bool Drawn(EnemyAI enemy)
        {
            if (enemy is SandWormAI worm && !worm.emerged && !worm.inEmergingState)
            {
                return false;
            }
            return enemy.skinnedMeshRenderers
                .Concat<Renderer>(enemy.meshRenderers)
                .Any(r => r != null && r.enabled && r.gameObject.activeInHierarchy && r.gameObject.layer != HiddenLayer);
        }

        private static Thing Monster(EnemyAI enemy)
        {
            return new Thing(enemy.GetInstanceID(), Sort.Monster, enemy.enemyType.enemyName, Of(enemy.transform.position + (Vector3.up * 0.8f)), enemy.isOutside ? 70 : 30) { Doing = enemy.currentBehaviourStateIndex };
        }

        private static void Listen(Known known, bool inside)
        {
            var ear = Of(Here.Me.gameplayCamera.transform.position);
            foreach (var enemy in Here.Enemies.Where(e => e.isOutside != inside))
            {
                var loud = new[] { enemy.creatureVoice, enemy.creatureSFX }
                    .Where(s => s != null && s.isPlaying && s.volume > 0.2f)
                    .Select(s => s.maxDistance * Clearly)
                    .DefaultIfEmpty(0)
                    .Max();
                known.Hear(Monster(enemy), Mathf.Min(loud, 30), ear, Time.time);
            }
        }

        private static void Scan(Known known)
        {
            if (!Here.Me.inTerminalMenu && !Here.Me.inSpecialInteractAnimation && Here.Landed && Time.time > _scanned + ScansEvery)
            {
                _scanned = Time.time;
                Controls.Scan();
            }
            foreach (var node in ((Dictionary<RectTransform, ScanNodeProperties>)Screen.GetValue(HUDManager.Instance)).Values)
            {
                var item = node == null || node.nodeType != 2 ? null : node.GetComponentInParent<GrabbableObject>();
                if (item != null)
                {
                    if (Lies(item, Here.Me.isInsideFactory))
                    {
                        known.Marked(Scrap(item), Time.time);
                    }
                    known.Scanned(item.GetInstanceID(), node!.scrapValue);
                }
            }
        }

        private static int Ground => NavMesh.AllAreas & ~(Area("Jump") | Area("Climb") | Area("SmallSpace"));

        private static int Blocks => (WalkableMap.Solid | LayerMask.GetMask("InteractableObject")) & ~Rails;

        // Rails, and the floors of stairs and walkways.
        private static int Rails => LayerMask.GetMask("Railing");

        private static int Area(string name)
        {
            var area = NavMesh.GetAreaFromName(name);
            return area < 0 ? 0 : 1 << area;
        }

        private static bool Steps(Numbers from, Numbers to)
        {
            if (!NavMesh.SamplePosition(Of(from), out var a, 0.6f, Ground)
                || !NavMesh.SamplePosition(Of(to), out var b, 0.9f, Ground)
                || Moves.Flat(b.position, Of(to)) > 0.5f)
            {
                return false;
            }
            if (!NavMesh.Raycast(a.position, b.position, out _, Ground))
            {
                return true;
            }
            // On a narrow walkway two places a step apart lie around a corner from each other.
            var far = Vector3.Distance(a.position, b.position);
            return far < Around
                && NavMesh.CalculatePath(a.position, b.position, Ground, Short)
                && Short.status == NavMeshPathStatus.PathComplete
                && Way(Short.corners) < (far * 1.5f) + 0.4f;

            static float Way(Vector3[] corners)
            {
                return corners.Skip(1).Select((c, i) => Vector3.Distance(corners[i], c)).Sum();
            }
        }

        private static bool Lit(Numbers place)
        {
            var at = Of(place);
            var me = Here.Me;
            var eye = me.gameplayCamera.transform;
            var torch = me.helmetLight != null && me.helmetLight.enabled || (me.currentlyHeldObjectServer is FlashlightItem light && light.isBeingUsed);
            if (!me.isInsideFactory)
            {
                return !Murky || Vector3.Distance(eye.position, at) < InTheMurk;
            }
            if ((torch && Vector3.Distance(eye.position, at) < Torch && Vector3.Angle(eye.forward, at - eye.position) < 35))
            {
                return true;
            }
            foreach (var lamp in _lights)
            {
                if (lamp == null || !lamp.isActiveAndEnabled)
                {
                    continue;
                }
                var from = lamp.transform.position;
                if ((from - at).sqrMagnitude > lamp.range * lamp.range * 0.5f || (lamp.type == LightType.Spot && Vector3.Angle(lamp.transform.forward, at - from) > lamp.spotAngle / 2))
                {
                    continue;
                }
                return true;
            }
            return false;
        }

        /// <summary>Outside: fog, an eclipse, or the evening.</summary>
        private static bool Murky => Here.Round.currentLevel.currentWeather is LevelWeatherType.Foggy or LevelWeatherType.Eclipsed || Here.DayPart > Dusk;

        /// <summary>Whether nothing stands in the way, the thing looked at aside.</summary>
        private static bool Clear(Thing thing, Numbers from, Numbers to)
        {
            if (!Physics.Linecast(Of(from), Of(to), out var hit, Blocks, QueryTriggerInteraction.Ignore))
            {
                return true;
            }
            return Vector3.Distance(hit.point, Of(to)) < 1.2f && IsPartOf(hit.collider, thing);
        }

        private static bool IsPartOf(Collider met, Thing thing)
        {
            switch (thing.Sort)
            {
                case Sort.Scrap:
                    return Id(met.GetComponentInParent<GrabbableObject>());
                case Sort.Monster:
                    return Id(met.GetComponentInParent<EnemyAI>());
                case Sort.Door:
                    return Id(met.GetComponentInParent<DoorLock>());
                case Sort.Gate:
                    return Id(met.GetComponentInParent<TerminalAccessibleObject>());
                case Sort.Exit:
                    var exit = met.GetComponentInParent<EntranceTeleport>();
                    return exit != null && exit.entranceId + 1 == thing.Id;
                case Sort.Trap:
                    return met.GetComponentInParent<Turret>() != null || met.GetComponentInParent<Landmine>() != null;
                default:
                    return false;
            }

            bool Id(Component? owner)
            {
                return owner != null && owner.GetInstanceID() == thing.Id;
            }
        }

        public static Numbers Of(Vector3 v)
        {
            return Threats.Numbers(v);
        }

        public static Vector3 Of(Numbers v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }
    }
}
