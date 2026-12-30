using System;
using System.Collections.Generic;
using System.Linq;

namespace Route.Planner.Thinking
{
    /// <summary>One walk into the facility and back to the ship.</summary>
    public sealed class Trip
    {
        public Trip(int? door, IReadOnlyList<int> pieces)
        {
            Door = door;
            Pieces = pieces;
        }

        /// <summary>The door to go in by, or null for the trip already under way inside.</summary>
        public int? Door { get; }

        public IReadOnlyList<int> Pieces { get; }
    }

    public sealed class DayPlan
    {
        public DayPlan(IReadOnlyList<Trip> trips, int value, float seconds)
        {
            Trips = trips;
            Value = value;
            Seconds = seconds;
        }

        public IReadOnlyList<Trip> Trips { get; }

        /// <summary>What the pieces still to fetch are worth together.</summary>
        public int Value { get; }

        /// <summary>From now until the last load is aboard.</summary>
        public float Seconds { get; }
    }

    /// <summary>
    /// Chooses which scrap to fetch, in what order and over which doors, so that the most value is aboard in the time
    /// left. It looks many choices ahead and keeps the most promising ones at each step, so a plan is good rather
    /// than proven best. No piece is taken that can't be brought back in time.
    /// </summary>
    public static class DayPlanner
    {
        /// <summary>What a plan looks at; beyond this, the least valuable pieces are left out.</summary>
        public const int MostPieces = 64;

        private const int Kept = 120;

        public static DayPlan Plan(DayMap map, Standing now, Pace pace)
        {
            var search = new Search(map, now, pace);
            return search.Run();
        }

        private enum Spot
        {
            Outside,
            Inside,
            Piece,
            Ship,
        }

        private sealed class Step
        {
            public Step? Before;
            public Spot Spot;
            public int Piece;
            public int? Door;
            public ulong Taken;
            public int Free;
            public bool BothHands;
            public bool Carrying;
            public float Weight;
            public float Seconds;
            public float SecondsHome;
            public int Value;
        }

        private sealed class Search
        {
            private readonly DayMap _map;
            private readonly Standing _now;
            private readonly Pace _pace;
            private readonly int[] _choices;
            private readonly float _worthOfSecond;

            public Search(DayMap map, Standing now, Pace pace)
            {
                _map = map;
                _now = now;
                _pace = pace;
                _choices = Enumerable
                    .Range(0, map.Pieces.Count)
                    .OrderByDescending(i => map.Pieces[i].Value)
                    .Take(MostPieces)
                    .ToArray();
                _worthOfSecond = _choices.Sum(i => map.Pieces[i].Value) / Math.Max(1f, now.SecondsLeft);
            }

            public DayPlan Run()
            {
                var start = new Step
                {
                    Spot = _now.Inside ? Spot.Inside : Spot.Outside,
                    Free = _now.Inside ? _now.FreeHands : _pace.Hands,
                    BothHands = _now.Inside && _now.HoldsBothHands,
                    Carrying = _now.Inside && _now.Carrying,
                    Weight = _now.Inside ? _now.Weight : 0,
                };
                start.SecondsHome = _now.Inside ? Home(_now.ToDoor, start.Weight) : 0;
                var best = start;
                var front = new List<Step> { start };
                while (front.Count > 0)
                {
                    var next = new Dictionary<(ulong, Spot, int, int, bool), Step>();
                    foreach (var step in front)
                    {
                        foreach (var after in After(step))
                        {
                            var key = (after.Taken, after.Spot, after.Piece, after.Free, after.BothHands);
                            if (!next.TryGetValue(key, out var same) || after.Seconds < same.Seconds)
                            {
                                next[key] = after;
                            }
                        }
                    }
                    foreach (var step in next.Values)
                    {
                        if (step.Value > best.Value || (step.Value == best.Value && Total(step) < Total(best)))
                        {
                            best = step;
                        }
                    }
                    front = next.Values
                        .OrderByDescending(s => s.Value - (Total(s) * _worthOfSecond))
                        .Take(Kept)
                        .ToList();
                }
                return Told(best);
            }

            private static float Total(Step step)
            {
                return step.Seconds + step.SecondsHome;
            }

            private IEnumerable<Step> After(Step step)
            {
                if (step.Carrying && Total(step) <= _now.SecondsLeft)
                {
                    yield return new Step
                    {
                        Before = step,
                        Spot = Spot.Ship,
                        Taken = step.Taken,
                        Free = _pace.Hands,
                        Seconds = Total(step) + _pace.SecondsAtShip,
                        Value = step.Value,
                    };
                }
                for (var choice = 0; choice < _choices.Length; choice++)
                {
                    var after = Fetch(step, choice);
                    if (after != null)
                    {
                        yield return after;
                    }
                }
            }

            private Step? Fetch(Step step, int choice)
            {
                var index = _choices[choice];
                var piece = _map.Pieces[index];
                var bit = 1UL << choice;
                if ((step.Taken & bit) != 0 || step.Free == 0 || (step.BothHands && (piece.BothHands || !_pace.SwapsBothHanded)))
                {
                    return null;
                }
                var (seconds, door) = Way(step, index);
                if (float.IsInfinity(seconds))
                {
                    return null;
                }
                var after = new Step
                {
                    Before = step,
                    Spot = Spot.Piece,
                    Piece = index,
                    Door = door,
                    Taken = step.Taken | bit,
                    Free = step.Free - 1,
                    BothHands = step.BothHands || piece.BothHands,
                    Carrying = true,
                    Weight = step.Weight + piece.Weight,
                    Seconds = step.Seconds + seconds + _pace.SecondsPerPiece,
                    Value = step.Value + piece.Value,
                };
                after.SecondsHome = HomeFrom(index, after.Weight);
                return Total(after) <= _now.SecondsLeft ? after : null;
            }

            private (float seconds, int? door) Way(Step step, int piece)
            {
                switch (step.Spot)
                {
                    case Spot.Piece:
                        return (Walk(_map.Between[step.Piece, piece], step.Weight), null);
                    case Spot.Inside:
                        return (Walk(_now.ToPiece[piece], step.Weight), null);
                    default:
                        var outside = step.Spot == Spot.Ship ? _map.ShipToDoor : _now.ToDoor;
                        var best = (seconds: float.PositiveInfinity, door: (int?)null);
                        for (var door = 0; door < _map.Doors; door++)
                        {
                            var seconds = Walk(outside[door] + _map.DoorToPiece[door, piece], step.Weight) + _pace.SecondsPerDoor;
                            if (seconds < best.seconds)
                            {
                                best = (seconds, door);
                            }
                        }
                        return best;
                }
            }

            private float HomeFrom(int piece, float weight)
            {
                var toDoor = new float[_map.Doors];
                for (var door = 0; door < toDoor.Length; door++)
                {
                    toDoor[door] = _map.PieceToDoor[piece, door];
                }
                return Home(toDoor, weight);
            }

            private float Home(float[] toDoor, float weight)
            {
                var best = float.PositiveInfinity;
                for (var door = 0; door < _map.Doors; door++)
                {
                    best = Math.Min(best, Walk(toDoor[door] + _map.ShipToDoor[door], weight) + _pace.SecondsPerDoor);
                }
                return best;
            }

            private float Walk(float metres, float weight)
            {
                return metres * (1 + weight) / _pace.MetresPerSecond;
            }

            private DayPlan Told(Step best)
            {
                var steps = new List<Step>();
                for (var step = best; step != null; step = step.Before)
                {
                    steps.Insert(0, step);
                }
                var trips = new List<Trip>();
                var pieces = new List<int>();
                int? door = null;
                foreach (var step in steps.Skip(1))
                {
                    if (step.Spot == Spot.Piece)
                    {
                        door = pieces.Count == 0 ? step.Door : door;
                        pieces.Add(step.Piece);
                        continue;
                    }
                    // A trip already under way is told even when it only leads home, so that the next one isn't
                    // taken for it.
                    trips.Add(new Trip(door, pieces));
                    pieces = new List<int>();
                    door = null;
                }
                if (pieces.Count > 0)
                {
                    trips.Add(new Trip(door, pieces));
                }
                return new DayPlan(trips, best.Value, Total(best));
            }
        }
    }
}
