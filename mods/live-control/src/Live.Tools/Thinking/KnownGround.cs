using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>
    /// The ground the player has seen, as a net of places a step apart. Ways lead over seen ground only; where a step
    /// beyond it is open, there is something left to explore.
    /// </summary>
    public sealed class KnownGround
    {
        public const float Step = 0.75f;
        private const float Storey = 1f;

        // Farther apart than this, two places stood at one after the other are no step but a fall or a ride.
        private const float Stride = 2.2f;

        // A miss over a wider pit is the end of the run; what lies behind it isn't worth that.
        private const float SafeGap = 0.8f;

        // A crossing starts this close to seen ground.
        private const float Beside = 1.6f;

        // Down a drop one can't be sure to come back.
        private const float NoWayBack = 30;

        // A rise from one place to the next that only stairs and ramps have.
        private const float Slope = 0.35f;

        // As often a stair that goes on is visited before it counts as explored.
        private const int StairVisits = 3;

        // Smaller openings are gaps in what was looked at, not ways on.
        private const int LeastOpening = 3;

        // Hidden behind a corner of its own, a spot seen from beside it stays a gap. It counts as explored once stood by.
        private const float StoodBy = 1.1f;

        // What a look around from an opening doesn't show this near is a nook, not a way on.
        private const float Nook = 2.4f;

        private static readonly (int x, int z)[] Directions = { (1, 0), (0, 1), (-1, 0), (0, -1), (1, 1), (-1, 1), (-1, -1), (1, -1) };

        // A turret takes a moment and a half from noticing somebody to the first shot: enough to run this far to cover.
        private const float Dash = 3.5f;

        // Within this of a big door, seen ground ends because of it. As deep a look counts as a passage.
        private const float Gateway = 6;

        // What a step costs where cover is that near.
        private const float DashWeight = 6;

        private readonly Dictionary<Func<Vector3, bool>, (int count, Dictionary<(int, int, int), float> depths)> _depths = new Dictionary<Func<Vector3, bool>, (int, Dictionary<(int, int, int), float>)>();
        private readonly Func<Vector3, Vector3, bool> _open;
        private readonly Dictionary<(int x, int y, int z), Vector3> _cells = new Dictionary<(int, int, int), Vector3>();
        private readonly Dictionary<((int, int, int) from, int direction), bool> _steps = new Dictionary<((int, int, int), int), bool>();
        private readonly Dictionary<(int x, int y, int z), HashSet<(int x, int y, int z)>> _trail = new Dictionary<(int x, int y, int z), HashSet<(int x, int y, int z)>>();
        private readonly HashSet<((int x, int y, int z) cell, int direction)> _shut = new HashSet<((int x, int y, int z) cell, int direction)>();
        private (int x, int y, int z)? _stood;
        private readonly HashSet<(int x, int y, int z)> _done = new HashSet<(int, int, int)>();
        private readonly Dictionary<(int x, int y, int z), int> _visits = new Dictionary<(int x, int y, int z), int>();
        private readonly Dictionary<(int x, int y, int z), float> _beyond = new Dictionary<(int x, int y, int z), float>();
        private IReadOnlyList<Crossing> _crossings = new Crossing[0];

        /// <param name="open">Whether one gets from a seen place to another one a step away.</param>
        public KnownGround(Func<Vector3, Vector3, bool> open)
        {
            _open = open;
        }

        public int Count => _cells.Count;

        public void Add(Vector3 place)
        {
            var key = Key(place);
            if (!_cells.ContainsKey(key))
            {
                _cells[key] = place;
            }
        }

        /// <summary>Where the player stands now. The way it came is a way back, whatever the steps between look like.</summary>
        public void Stand(Vector3 place)
        {
            Add(place);
            var here = Key(place);
            if (_stood != null && _stood.Value != here)
            {
                var before = _cells[_stood.Value];
                if (Vector3.Distance(before, place) < Stride && MathF.Abs(before.Y - place.Y) < Storey)
                {
                    Link(_stood.Value, here);
                    Link(here, _stood.Value);
                }
            }
            _stood = here;
        }

        /// <summary>The metres, as the crow flies, from a place to the nearest one the player has stood at.</summary>
        public float FromTrail(Vector3 place)
        {
            var least = float.PositiveInfinity;
            foreach (var stood in _trail.Keys)
            {
                least = MathF.Min(least, Vector3.DistanceSquared(_cells[stood], place));
            }
            return MathF.Sqrt(least);
        }

        /// <summary>From here one doesn't get on towards a place, whatever it looks like.</summary>
        public void Shut(Vector3 at, Vector3 towards)
        {
            var way = new Vector3(towards.X - at.X, 0, towards.Z - at.Z);
            if (way.Length() < 0.1f)
            {
                return;
            }
            way = Vector3.Normalize(way);
            foreach (var cell in _cells.Where(c => Vector3.Distance(c.Value, at) < StoodBy).Select(c => c.Key).ToList())
            {
                for (var i = 0; i < Directions.Length; i++)
                {
                    if (Vector3.Dot(Vector3.Normalize(new Vector3(Directions[i].x, 0, Directions[i].z)), way) > 0.6f)
                    {
                        _shut.Add((cell, i));
                    }
                }
            }
        }

        /// <summary>Where the ground one gets to ends though seen ground goes on beside it: the step between, and whether it was walked against something there.</summary>
        public List<(Vector3 from, Vector3 to, bool shut)> Ends(Vector3 from, bool bothHands)
        {
            var reached = Search(from, bothHands, _ => (0, 0), null);
            var ends = new List<(Vector3, Vector3, bool)>();
            foreach (var cell in reached.Keys)
            {
                for (var i = 0; i < Directions.Length; i++)
                {
                    var next = Neighbour(cell, i);
                    if (next != null && !reached.ContainsKey(next.Value))
                    {
                        ends.Add((_cells[cell], _cells[next.Value], _shut.Contains((cell, i))));
                    }
                }
            }
            return ends;
        }

        /// <summary>The seen ground around a place drawn from above, one letter a cell, north up: R one gets there, L and it leads on, X a step from there is shut, o seen only, l and it leads on.</summary>
        public List<string> Drawn(Vector3 around, bool bothHands, int cells)
        {
            var reached = Search(around, bothHands, _ => (0, 0), null);
            var (x, y, z) = Key(around);
            var lines = new List<string>();
            for (var up = 1; up >= -2; up--)
            {
                lines.Add($"storey {y + up}, x from {(x - cells) * Step:0.0}, z down from {(z + cells) * Step:0.0}");
                for (var north = cells; north >= -cells; north--)
                {
                    lines.Add(string.Concat(Enumerable.Range(-cells, (2 * cells) + 1).Select(east =>
                    {
                        var cell = (x + east, y + up, z + north);
                        return !_cells.ContainsKey(cell) ? "." : reached.ContainsKey(cell) ? (Leads(cell) ? "L" : _shut.Any(s => s.cell == cell) ? "X" : "R") : Leads(cell) ? "l" : "o";
                    })));
                }
            }
            return lines;
        }

        private void Link((int x, int y, int z) from, (int x, int y, int z) to)
        {
            if (!_trail.TryGetValue(from, out var links))
            {
                _trail[from] = links = new HashSet<(int x, int y, int z)>();
            }
            links.Add(to);
        }

        public bool Has(Vector3 place)
        {
            return Nearest(place, 1) != null;
        }

        /// <summary>Ladders, drops and jumps. Those that don't start at seen ground are left out.</summary>
        /// <param name="bold">Over wide pits too.</param>
        public void Cross(IEnumerable<Crossing> crossings, bool bold = false)
        {
            _crossings = crossings
                .Where(c => (c.Ladder || bold || c.Gap <= SafeGap) && Nearest(c.From, 2) != null && (c.Ladder || Nearest(c.To, 2) != null))
                .ToList();
        }

        /// <summary>A door was opened or unlocked: the steps there are tried anew.</summary>
        public void Changed()
        {
            _steps.Clear();
        }

        /// <summary>Nothing more to find at a place: the openings near it are not offered again.</summary>
        public void Explored(Vector3 place, float within = Nook)
        {
            foreach (var cell in _cells)
            {
                if (Vector3.Distance(cell.Value, place) >= within)
                {
                    continue;
                }
                // A stair leads somewhere, so one visit that showed nothing more of it doesn't settle it.
                _visits.TryGetValue(cell.Key, out var visits);
                _visits[cell.Key] = ++visits;
                if (visits >= StairVisits || !StairLeads(cell.Key))
                {
                    _done.Add(cell.Key);
                }
            }
        }

        /// <summary>A gate went up at a place: it leads on from there, though all around it was explored.</summary>
        public void Reopen(Vector3 place)
        {
            _steps.Clear();
            _done.RemoveWhere(c => _cells.TryGetValue(c, out var at) && Vector3.Distance(at, place) < Gateway);
            _shut.RemoveWhere(s => _cells.TryGetValue(s.cell, out var at) && Vector3.Distance(at, place) < Gateway);
            foreach (var spot in Beyond(place, Gateway))
            {
                Into(spot, Gateway);
            }
        }

        /// <summary>
        /// Everything seen is worked through and nothing was left: every opening counts again, and so does every step that
        /// seemed shut. A step is walked against for many reasons, and most of them pass.
        /// </summary>
        public void LookAgain()
        {
            _done.Clear();
            _visits.Clear();
            _shut.Clear();
        }

        /// <summary>The steps about a place that seemed shut are tried anew.</summary>
        public void Unshut(Vector3 place, float within)
        {
            _shut.RemoveWhere(s => _cells.TryGetValue(s.cell, out var at) && Vector3.Distance(at, place) < within);
        }

        /// <summary>The nearest step from about a place onto floor not seen yet, or null when none is left.</summary>
        public (Vector3 to, bool stairs)? Onward(Vector3 place)
        {
            (Vector3, bool)? onward = null;
            var least = float.PositiveInfinity;
            foreach (var cell in _cells)
            {
                var far = Vector3.Distance(cell.Value, place);
                if (far >= Nook || _done.Contains(cell.Key))
                {
                    continue;
                }
                for (var i = 0; i < Directions.Length; i++)
                {
                    var to = cell.Value + new Vector3(Directions[i].x * Step, 0, Directions[i].z * Step);
                    var stairs = Climbs(cell.Key, i);
                    // Down a stair goes before the edge beside it.
                    var score = far + (stairs ? 0 : Nook);
                    if (score < least && Neighbour(cell.Key, i) == null && Free(cell.Key, i, to))
                    {
                        least = score;
                        onward = (to, stairs);
                    }
                }
            }
            return onward;
        }

        /// <summary>Whether the ground rises or falls up to a place from the side opposite to a direction: a stair goes on that way.</summary>
        private bool Climbs((int x, int y, int z) cell, int direction)
        {
            var behind = direction < 4 ? (direction + 2) % 4 : 4 + ((direction + 2) % 4);
            return Neighbour(cell, behind) is (int, int, int) before && MathF.Abs(_cells[before].Y - _cells[cell].Y) > Slope;
        }

        /// <summary>Whether a stair goes on from a place into what has not been seen.</summary>
        private bool StairLeads((int x, int y, int z) cell)
        {
            return Enumerable.Range(0, Directions.Length)
                .Any(i => Climbs(cell, i) && Neighbour(cell, i) == null && Free(cell, i, _cells[cell] + new Vector3(Directions[i].x * Step, 0, Directions[i].z * Step)));
        }

        /// <summary>The way over seen ground with the least walking and danger, or null.</summary>
        public IReadOnlyList<Vector3>? Way(Vector3 from, Vector3 to, bool bothHands, IReadOnlyList<Danger> dangers)
        {
            var goal = Nearest(to, 3);
            if (goal == null)
            {
                return null;
            }
            var fears = Fears(dangers);
            var found = Search(from, bothHands, fears, goal);
            if (!found.ContainsKey(goal.Value))
            {
                return null;
            }
            return Straightened(from, Trace(found, goal.Value), to, fears);
        }

        /// <summary>How far each seen place is, danger counted as extra metres.</summary>
        public Distances From(Vector3 from, bool bothHands, IReadOnlyList<Danger> dangers)
        {
            return new Distances(this, Search(from, bothHands, Fears(dangers), null));
        }

        /// <summary>The metres over seen ground from one place to another, or null when it is further than asked or there is no such way.</summary>
        public float? Between(Vector3 from, Vector3 to, float most)
        {
            var goal = Nearest(to, 3);
            return goal != null && Around(from, most).TryGetValue(goal.Value, out var metres) ? metres : (float?)null;
        }

        /// <summary>
        /// How near something slow comes to a player on the way from one place to another, when it sets out now: the
        /// metres left between them where they are fewest.
        /// </summary>
        /// <param name="pace">Its speed as a part of the player's.</param>
        public float Clearance(Vector3 from, Vector3 to, bool bothHands, IReadOnlyList<Danger> dangers, Vector3 slow, float pace, float most)
        {
            var goal = Nearest(to, 3);
            var found = goal == null ? null : Search(from, bothHands, Fears(dangers), goal);
            if (found == null || !found.ContainsKey(goal!.Value))
            {
                return most;
            }
            var reach = Around(slow, most);
            var least = most;
            (int, int, int)? cell = goal;
            while (cell != null)
            {
                var (before, _, walked) = found[cell.Value];
                if (reach.TryGetValue(cell.Value, out var far))
                {
                    least = MathF.Min(least, far - (walked * pace));
                }
                cell = before;
            }
            return least;
        }

        /// <summary>The seen places within some metres on foot.</summary>
        private Dictionary<(int, int, int), float> Around(Vector3 from, float most)
        {
            var reached = new Dictionary<(int, int, int), float>();
            var start = Nearest(from, 3);
            if (start == null)
            {
                return reached;
            }
            var open = new SortedSet<(float metres, (int, int, int) cell)> { (0, start.Value) };
            while (open.Count > 0)
            {
                var (metres, cell) = open.Min;
                open.Remove(open.Min);
                if (reached.ContainsKey(cell))
                {
                    continue;
                }
                reached[cell] = metres;
                for (var i = 0; i < Directions.Length; i++)
                {
                    var next = Neighbour(cell, i);
                    if (next == null || reached.ContainsKey(next.Value) || !Free(cell, i, _cells[next.Value]))
                    {
                        continue;
                    }
                    var far = metres + Vector3.Distance(_cells[cell], _cells[next.Value]);
                    if (far <= most)
                    {
                        open.Add((far, next.Value));
                    }
                }
            }
            return reached;
        }

        /// <summary>What a step onto each endangered place costs, as metres. What walks is measured over the ground.</summary>
        private Func<(int, int, int), (float near, float shot)> Fears(IReadOnlyList<Danger> dangers)
        {
            var walkers = dangers
                .Where(d => d.Walks)
                .Select(d => (danger: d, reach: Around(d.Center, d.Radius)))
                .ToList();
            var fears = new Dictionary<(int, int, int), float>();
            foreach (var (danger, reach) in walkers)
            {
                foreach (var place in reach)
                {
                    fears.TryGetValue(place.Key, out var before);
                    fears[place.Key] = before + Fear(danger, place.Value);
                }
            }
            // One seen beyond the ground known so far is measured as the crow flies.
            var guns = dangers.Where(d => d.Covers != null).Select(d => (gun: d, depths: Depths(d.Covers!))).ToList();
            var others = dangers.Where(d => !d.Walks && d.Covers == null).Concat(walkers.Where(w => w.reach.Count == 0).Select(w => w.danger)).ToList();
            return cell =>
            {
                fears.TryGetValue(cell, out var fear);
                return _cells.TryGetValue(cell, out var place)
                    ? (fear + others.Sum(d => Fear(d, Vector3.Distance(place, d.Center))), guns.Sum(g => Shot(g.gun, place, g.depths.TryGetValue(cell, out var depth) ? depth : 0)))
                    : (fear, 0);
            };
        }

        private static float Shot(Danger gun, Vector3 place, float depth)
        {
            var weight = depth > Dash ? gun.Weight : DashWeight;
            return depth > 0 && Vector3.Distance(place, gun.Center) < gun.Radius ? weight * Step : 0;
        }

        /// <summary>Whether cover from a line of fire is too far from a place to be reached before the first shot.</summary>
        public bool DeepInFire(Vector3 place, Func<Vector3, bool> covers)
        {
            var cell = Nearest(place, 2);
            return covers(place) && (cell == null || (Depths(covers).TryGetValue(cell.Value, out var depth) && depth > Dash));
        }

        /// <summary>For each seen place in a line of fire, the metres on foot to the nearest seen place outside it.</summary>
        private Dictionary<(int, int, int), float> Depths(Func<Vector3, bool> covers)
        {
            if (_depths.TryGetValue(covers, out var known) && known.count == _cells.Count)
            {
                return known.depths;
            }
            var under = new HashSet<(int, int, int)>(_cells.Where(c => covers(c.Value)).Select(c => c.Key));
            var depths = under.ToDictionary(c => c, _ => float.PositiveInfinity);
            var open = new SortedSet<(float metres, (int, int, int) cell)>();
            foreach (var cell in under)
            {
                Reach(cell, 0, n => !under.Contains(n), _ => cell);
            }
            while (open.Count > 0)
            {
                var (metres, cell) = open.Min;
                open.Remove(open.Min);
                if (metres <= depths[cell])
                {
                    Reach(cell, metres, under.Contains, n => n);
                }
            }
            _depths[covers] = (_cells.Count, depths);
            return depths;

            void Reach((int, int, int) from, float metres, Func<(int, int, int), bool> counts, Func<(int, int, int), (int, int, int)> which)
            {
                for (var i = 0; i < Directions.Length; i++)
                {
                    var next = Neighbour(from, i);
                    if (next == null || !counts(next.Value) || !Free(from, i, _cells[next.Value]))
                    {
                        continue;
                    }
                    var far = metres + Vector3.Distance(_cells[from], _cells[next.Value]);
                    var cell = which(next.Value);
                    if (far < depths[cell])
                    {
                        depths[cell] = far;
                        open.Add((far, cell));
                    }
                }
            }
        }

        private static float Fear(Danger danger, float far)
        {
            return far < danger.Radius ? danger.Weight * (1 - (far / danger.Radius) + 0.2f) * Step : 0;
        }

        /// <summary>Whether a place lies on stairs or a ramp.</summary>
        private bool Slopes((int, int, int) cell)
        {
            return Enumerable.Range(0, Directions.Length)
                .Any(i => Neighbour(cell, i) is (int, int, int) next && MathF.Abs(_cells[next].Y - _cells[cell].Y) > Slope);
        }

        /// <summary>
        /// Where seen ground goes on into what has not been seen: a place at each opening, how wide it is, and whether it is
        /// on stairs, which lead on however narrow they are.
        /// </summary>
        public List<(Vector3 place, int size, bool stairs)> Openings()
        {
            var edge = new HashSet<(int, int, int)>(_cells.Keys.Where(k => !_done.Contains(k) && Leads(k)));
            var openings = new List<(Vector3, int, bool)>();
            while (edge.Count > 0)
            {
                var first = edge.First();
                edge.Remove(first);
                var group = new List<(int x, int y, int z)> { first };
                for (var i = 0; i < group.Count && i < 40; i++)
                {
                    foreach (var (x, z) in Directions)
                    {
                        for (var y = -1; y <= 1; y++)
                        {
                            var next = (group[i].x + x, group[i].y + y, group[i].z + z);
                            if (edge.Remove(next))
                            {
                                group.Add(next);
                            }
                        }
                    }
                }
                var step = group.Where(c => Slopes(c)).Select(c => ((int, int, int)?)c).FirstOrDefault();
                if (step != null || group.Count >= LeastOpening)
                {
                    openings.Add((_cells[step ?? group[group.Count / 2]], group.Count, step != null));
                }
            }
            foreach (var ladder in _crossings.Where(c => c.Ladder && Nearest(c.To, 2) == null))
            {
                openings.Add((ladder.To, LeastOpening, false));
            }
            return openings;
        }

        /// <summary>From where the player stood, the eye went on over a place at the end of seen ground, this many metres.</summary>
        public void Into(Vector3 place, float metres)
        {
            var key = Key(place);
            _beyond[key] = _beyond.TryGetValue(key, out var before) ? MathF.Max(before, metres) : metres;
        }

        /// <summary>How far the eye has gone on past an opening: a passage shows deep, a nook ends at its wall. Null when nobody looked in.</summary>
        public float? Depth(Vector3 place)
        {
            var middle = Key(place);
            float? most = null;
            for (var x = -2; x <= 2; x++)
            {
                for (var z = -2; z <= 2; z++)
                {
                    for (var y = -1; y <= 1; y++)
                    {
                        if (_beyond.TryGetValue((middle.x + x, middle.y + y, middle.z + z), out var metres))
                        {
                            most = MathF.Max(most ?? 0, metres);
                        }
                    }
                }
            }
            return most;
        }

        /// <summary>Seen places around one, nearest first.</summary>
        public List<Vector3> Near(Vector3 place, float within)
        {
            return _cells.Values
                .Where(c => Vector3.Distance(c, place) < within)
                .OrderBy(c => Vector3.Distance(c, place))
                .ToList();
        }

        /// <summary>Where the floor would go on beside seen ground, within some metres: worth a look from where one stands.</summary>
        public List<Vector3> Beyond(Vector3 near, float within)
        {
            var beyond = new List<Vector3>();
            foreach (var cell in _cells)
            {
                if (Vector3.Distance(cell.Value, near) > within)
                {
                    continue;
                }
                for (var i = 0; i < Directions.Length; i++)
                {
                    if (Neighbour(cell.Key, i) == null)
                    {
                        beyond.Add(cell.Value + new Vector3(Directions[i].x * Step, 0, Directions[i].z * Step));
                    }
                }
            }
            return beyond;
        }

        /// <summary>Whether something is still left to see from a place at an opening.</summary>
        public bool Opens(Vector3 place)
        {
            var cell = Nearest(place, 1);
            return cell == null || (!_done.Contains(cell.Value) && Leads(cell.Value));
        }

        private bool Leads((int x, int y, int z) cell)
        {
            for (var i = 0; i < Directions.Length; i++)
            {
                if (Neighbour(cell, i) == null && Free(cell, i, _cells[cell] + new Vector3(Directions[i].x * Step, 0, Directions[i].z * Step)))
                {
                    return true;
                }
            }
            return false;
        }

        private bool Free((int, int, int) from, int direction, Vector3 to)
        {
            if (_shut.Contains((from, direction)))
            {
                return false;
            }
            // Of ground not seen yet only whether a step leads there now is asked, so it is not kept.
            var seen = _cells.ContainsKey(Key(to));
            if (seen && _steps.TryGetValue((from, direction), out var known))
            {
                return known;
            }
            var open = _open(_cells[from], to);
            if (seen)
            {
                _steps[(from, direction)] = open;
            }
            return open;
        }

        private (int x, int y, int z)? Neighbour((int x, int y, int z) cell, int direction)
        {
            var (x, z) = Directions[direction];
            foreach (var y in new[] { 0, 1, -1 })
            {
                var key = (cell.x + x, cell.y + y, cell.z + z);
                if (_cells.TryGetValue(key, out var place) && MathF.Abs(place.Y - _cells[cell].Y) < 0.9f)
                {
                    return key;
                }
            }
            return null;
        }

        private Dictionary<(int, int, int), ((int, int, int)? before, float metres, float walked)> Search(Vector3 from, bool bothHands, Func<(int, int, int), (float near, float shot)> fears, (int, int, int)? goal)
        {
            var found = new Dictionary<(int, int, int), ((int, int, int)?, float, float)>();
            var start = Nearest(from, 3);
            if (start == null)
            {
                return found;
            }
            // Who stands in a danger already walks out of it for little; only going deeper in counts in full.
            var here = fears(start.Value).near;
            var over = new Dictionary<(int, int, int), List<((int, int, int) to, float metres)>>();
            foreach (var crossing in _crossings.Where(c => c.Passable(bothHands)))
            {
                var a = Nearest(crossing.From, 2);
                var b = Nearest(crossing.To, 2);
                if (a == null || b == null)
                {
                    continue;
                }
                if (!over.TryGetValue(a.Value, out var list))
                {
                    over[a.Value] = list = new List<((int, int, int), float)>();
                }
                list.Add((b.Value, Vector3.Distance(crossing.From, crossing.To) + (crossing.From.Y - crossing.To.Y > 1.5f && !crossing.Ladder ? NoWayBack : 3)));
            }
            var open = new SortedSet<(float metres, (int, int, int) cell)> { (0, start.Value) };
            var best = new Dictionary<(int, int, int), float> { [start.Value] = 0 };
            var before = new Dictionary<(int, int, int), (int, int, int)>();
            while (open.Count > 0)
            {
                var (metres, cell) = open.Min;
                open.Remove(open.Min);
                var known = before.TryGetValue(cell, out var b);
                found[cell] = (known ? b : ((int, int, int)?)null, metres, known ? found[b].Item3 + Vector3.Distance(_cells[b], _cells[cell]) : 0);
                if (goal != null && cell == goal.Value)
                {
                    break;
                }
                for (var i = 0; i < Directions.Length; i++)
                {
                    var next = Neighbour(cell, i);
                    if (next != null && !found.ContainsKey(next.Value) && Free(cell, i, _cells[next.Value]))
                    {
                        Reach(cell, next.Value, metres + Vector3.Distance(_cells[cell], _cells[next.Value]) + Dread(next.Value));
                    }
                }
                if (_trail.TryGetValue(cell, out var trail))
                {
                    foreach (var next in trail.Where(t => !found.ContainsKey(t)))
                    {
                        Reach(cell, next, metres + Vector3.Distance(_cells[cell], _cells[next]) + Dread(next));
                    }
                }
                if (over.TryGetValue(cell, out var across))
                {
                    foreach (var (to, far) in across.Where(a => !found.ContainsKey(a.to)))
                    {
                        Reach(cell, to, metres + far);
                    }
                }
            }
            return found;

            float Dread((int, int, int) cell)
            {
                var (near, shot) = fears(cell);
                return MathF.Max(near * 0.1f, near - here) + shot;
            }

            void Reach((int, int, int) cell, (int, int, int) next, float metres)
            {
                if (best.TryGetValue(next, out var was))
                {
                    if (was <= metres)
                    {
                        return;
                    }
                    open.Remove((was, next));
                }
                best[next] = metres;
                before[next] = cell;
                open.Add((metres, next));
            }
        }


        private List<Vector3> Trace(Dictionary<(int, int, int), ((int, int, int)? before, float metres, float walked)> found, (int, int, int) goal)
        {
            var way = new List<Vector3>();
            (int, int, int)? cell = goal;
            while (cell != null)
            {
                way.Add(_cells[cell.Value]);
                cell = found[cell.Value].before;
            }
            way.Reverse();
            return way;
        }

        /// <summary>Leaves out the corners one can walk past in a straight line over seen, open, safe ground.</summary>
        private IReadOnlyList<Vector3> Straightened(Vector3 from, List<Vector3> way, Vector3 to, Func<(int, int, int), (float near, float shot)> fears)
        {
            var corners = new List<Vector3> { from };
            var at = 0;
            while (at < way.Count - 1)
            {
                var far = at + 1;
                for (var next = Math.Min(way.Count - 1, at + 16); next > at + 1; next--)
                {
                    if (Straight(way[at], way[next], fears))
                    {
                        far = next;
                        break;
                    }
                }
                at = far;
                corners.Add(way[at]);
            }
            if (corners.Count == 1 || Vector3.Distance(corners[corners.Count - 1], to) < Beside)
            {
                corners.Add(to);
            }
            return corners;
        }

        private bool Straight(Vector3 a, Vector3 b, Func<(int, int, int), (float near, float shot)> fears)
        {
            if (MathF.Abs(a.Y - b.Y) > 0.4f || !_open(a, b))
            {
                return false;
            }
            if (_shut.Count > 0 && _shut.Any(s => Vector3.Distance(_cells[s.cell], a) < StoodBy && Vector3.Dot(Vector3.Normalize(b - a), Vector3.Normalize(new Vector3(Directions[s.direction].x, 0, Directions[s.direction].z))) > 0.8f))
            {
                return false;
            }
            var steps = (int)MathF.Ceiling(Vector3.Distance(a, b) / (Step / 2));
            for (var i = 1; i < steps; i++)
            {
                var place = Vector3.Lerp(a, b, i / (float)steps);
                if (!_cells.ContainsKey(Key(place)) || fears(Key(place)) != (0, 0))
                {
                    return false;
                }
            }
            return true;
        }

        private (int x, int y, int z)? Nearest(Vector3 place, int steps)
        {
            var middle = Key(place);
            (int, int, int)? best = null;
            var least = (steps * Step) + 0.4f;
            for (var x = -steps; x <= steps; x++)
            {
                for (var z = -steps; z <= steps; z++)
                {
                    for (var y = -1; y <= 1; y++)
                    {
                        var key = (middle.x + x, middle.y + y, middle.z + z);
                        if (_cells.TryGetValue(key, out var cell) && Vector3.Distance(cell, place) < least)
                        {
                            best = key;
                            least = Vector3.Distance(cell, place);
                        }
                    }
                }
            }
            return best;
        }

        private static (int x, int y, int z) Key(Vector3 place)
        {
            return ((int)MathF.Round(place.X / Step), (int)MathF.Round(place.Y / Storey), (int)MathF.Round(place.Z / Step));
        }

        public sealed class Distances
        {
            private readonly KnownGround _ground;
            private readonly Dictionary<(int, int, int), ((int, int, int)? before, float metres, float walked)> _found;

            internal Distances(KnownGround ground, Dictionary<(int, int, int), ((int, int, int)? before, float metres, float walked)> found)
            {
                _ground = ground;
                _found = found;
            }

            public float? To(Vector3 place)
            {
                var cell = _ground.Nearest(place, 3);
                return cell != null && _found.TryGetValue(cell.Value, out var there) ? there.metres : (float?)null;
            }

            /// <summary>The metres on the feet alone, on that same way.</summary>
            public float? Walk(Vector3 place)
            {
                var cell = _ground.Nearest(place, 3);
                return cell != null && _found.TryGetValue(cell.Value, out var there) ? there.walked : (float?)null;
            }

            /// <summary>The seen places one gets to, with their distances.</summary>
            public IEnumerable<(Vector3 place, float metres)> All()
            {
                return _found.Select(f => (_ground._cells[f.Key], f.Value.metres));
            }
        }
    }
}
