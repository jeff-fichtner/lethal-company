using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Live.Tools.Thinking;

namespace Route.Guide.Thinking
{
    /// <summary>One walk without a door or a ride in it.</summary>
    public sealed class Walk
    {
        public Walk(IReadOnlyList<Vector3> corners, IReadOnlyList<Danger> dangers)
        {
            Corners = corners;
            Metres = Way.Length(corners);
            Exposure = Way.Exposure(corners, dangers);
        }

        public IReadOnlyList<Vector3> Corners { get; }

        public float Metres { get; }

        /// <summary>The metres through dangers, each times its danger's weight.</summary>
        public float Exposure { get; }

        /// <summary>What a danger on the way is worth avoiding by, in metres of walking.</summary>
        public float Cost => Metres + Exposure;
    }

    /// <summary>Finds ways through one level: past its dangers, and over the elevator where no stairs lead.</summary>
    public sealed class Ways
    {
        /// <summary>What the elevator costs, as metres of walking: calling it, the ride and its doors.</summary>
        public const float LiftRide = 90f;

        // Beyond these, a way around a danger is no longer looked for.
        private const int Detours = 40;

        private readonly IGround _ground;
        private readonly Level _level;
        private readonly Dictionary<(Vector3, Vector3, bool), float> _known = new Dictionary<(Vector3, Vector3, bool), float>();
        private readonly Dictionary<(Vector3, Vector3, bool), IReadOnlyList<Walk>?> _kept = new Dictionary<(Vector3, Vector3, bool), IReadOnlyList<Walk>?>();

        public Ways(IGround ground, Level level)
        {
            _ground = ground;
            _level = level;
        }

        /// <summary>The walks between two places that stay put; remembered, as looking for ways around dangers is slow.</summary>
        public IReadOnlyList<Walk>? Kept(Vector3 from, Vector3 to, bool bothHands)
        {
            if (!_kept.TryGetValue((from, to, bothHands), out var walks))
            {
                walks = Find(from, to, bothHands);
                _kept[(from, to, bothHands)] = walks;
            }
            return walks;
        }

        /// <summary>What the way costs, or infinity where none leads; remembered.</summary>
        public float Known(Vector3 from, Vector3 to, bool bothHands)
        {
            if (!_known.TryGetValue((from, to, bothHands), out var cost))
            {
                cost = Cost(from, to, bothHands);
                _known[(from, to, bothHands)] = cost;
            }
            return cost;
        }

        public bool Knows(Vector3 from, Vector3 to, bool bothHands)
        {
            return _known.ContainsKey((from, to, bothHands));
        }

        public float Cost(Vector3 from, Vector3 to, bool bothHands)
        {
            var direct = Direct(from, to, bothHands);
            if (direct != null)
            {
                return direct.Cost;
            }
            return Rides()
                .Select(r => Leg(from, r.on, bothHands) + LiftRide + Leg(r.off, to, bothHands))
                .DefaultIfEmpty(float.PositiveInfinity)
                .Min();
        }

        /// <summary>The walks that lead there, two of them with the elevator between, or null where no way leads.</summary>
        public IReadOnlyList<Walk>? Find(Vector3 from, Vector3 to, bool bothHands)
        {
            var direct = Around(from, to, bothHands);
            if (direct != null)
            {
                return new[] { direct };
            }
            IReadOnlyList<Walk>? best = null;
            foreach (var (on, off) in Rides())
            {
                var before = Around(from, on, bothHands);
                var after = before == null ? null : Around(off, to, bothHands);
                if (after != null && (best == null || before!.Cost + after.Cost < best.Sum(w => w.Cost)))
                {
                    best = new[] { before!, after };
                }
            }
            return best;
        }

        private IEnumerable<(Vector3 on, Vector3 off)> Rides()
        {
            if (_level.Lift != null)
            {
                yield return (_level.Lift.Top, _level.Lift.Bottom);
                yield return (_level.Lift.Bottom, _level.Lift.Top);
            }
        }

        private float Leg(Vector3 from, Vector3 to, bool bothHands)
        {
            return Direct(from, to, bothHands)?.Cost ?? float.PositiveInfinity;
        }

        private Walk? Direct(Vector3 from, Vector3 to, bool bothHands)
        {
            var corners = _ground.Way(from, to, bothHands);
            return corners == null ? null : new Walk(corners, _level.Dangers);
        }

        /// <summary>The direct way, or one through a place that leads around the dangers on it for less.</summary>
        private Walk? Around(Vector3 from, Vector3 to, bool bothHands)
        {
            var best = Direct(from, to, bothHands);
            if (best == null || best.Exposure <= 0)
            {
                return best;
            }
            var near = _level.Places
                .OrderBy(p => Vector3.Distance(from, p) + Vector3.Distance(p, to))
                .Take(Detours);
            foreach (var place in near)
            {
                var first = Direct(from, place, bothHands);
                if (first == null || first.Cost >= best.Cost)
                {
                    continue;
                }
                var second = Direct(place, to, bothHands);
                if (second != null && first.Cost + second.Cost < best.Cost)
                {
                    best = new Walk(first.Corners.Concat(second.Corners.Skip(1)).ToArray(), _level.Dangers);
                }
            }
            return best;
        }
    }
}
