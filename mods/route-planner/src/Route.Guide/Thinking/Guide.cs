using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Route.Planner.Thinking;

namespace Route.Guide.Thinking
{
    /// <summary>
    /// Keeps the player's course. The errand stands until something happens to it, so that the line doesn't jump
    /// about; the way to its next stop follows the player.
    /// </summary>
    public sealed class Guide
    {
        /// <summary>This much further from the next stop than before, the player is going somewhere else.</summary>
        public const float Strayed = 15f;

        // A piece this far from where it was has been moved, or has landed after a fall.
        private const float Moved = 1f;

        private readonly IGround _ground;
        private readonly Pace _pace;
        private Level? _level;
        private Ways? _ways;
        private Errand? _errand;
        private Course? _course;
        private (bool inside, bool aboard, int hands, int free, bool carrying, bool both) _for;
        private Dictionary<int, Vector3> _things = new Dictionary<int, Vector3>();
        private float _nearest;
        private Stop _nearestTo;

        /// <param name="pace">Its hands are not used: the scene tells how many are there for scrap.</param>
        public Guide(IGround ground, Pace pace)
        {
            _ground = ground;
            _pace = pace;
        }

        /// <summary>How often an errand was chosen, for the log and the tests.</summary>
        public int Plans { get; private set; }

        public void Forget()
        {
            _level = null;
            _errand = null;
            _course = null;
        }

        /// <summary>
        /// Measures between the places of the level for as long as <paramref name="goOn"/> allows, and tells whether
        /// all of it is known. A big facility takes too long for one frame.
        /// </summary>
        public bool Measure(Scene scene, Level level, Func<bool> goOn)
        {
            var ways = On(level);
            foreach (var (from, to, bothHands) in Pairs(scene, level))
            {
                if (ways.Knows(from, to, bothHands))
                {
                    continue;
                }
                if (!goOn())
                {
                    return false;
                }
                ways.Known(from, to, bothHands);
            }
            return true;
        }

        /// <summary>The course from where the player stands now, or null when there is none to show.</summary>
        public Course? Update(Scene scene, Level level)
        {
            var ways = On(level);
            var now = (scene.Inside, scene.Aboard, scene.Hands, scene.FreeHands, scene.Carrying, scene.HoldsBothHands);
            var sameSide = _for.inside == scene.Inside;
            var happened = _errand == null || now != _for || HaveChanged(scene.Things);
            var course = happened ? null : Course.Of(_errand!, scene, level, ways, _pace);
            if (!happened && course == null)
            {
                // In the air or in the elevator no way leads from here: the course stands until the player is on the ground.
                return _course;
            }
            if (happened || IsLate(course!, scene) || HasStrayed(course!))
            {
                var errand = Choose(scene, level, ways);
                course = Course.Of(errand, scene, level, ways, _pace);
                if (course == null)
                {
                    return sameSide ? _course : _course = null;
                }
                _errand = errand;
                _for = now;
                _things = scene.Things.ToDictionary(t => t.Id, t => t.At);
                Plans++;
                Reach(course);
            }
            _course = course;
            return course;
        }

        private bool HaveChanged(IReadOnlyList<Thing> things)
        {
            return things.Count != _things.Count
                || things.Any(t => !_things.TryGetValue(t.Id, out var before) || Vector3.Distance(before, t.At) > Moved);
        }

        private static bool IsLate(Course course, Scene scene)
        {
            return course.Errand.Things.Count > 0 && course.Seconds > scene.SecondsLeft;
        }

        private bool HasStrayed(Course course)
        {
            if (course.Legs.Count == 0)
            {
                return false;
            }
            var first = course.Legs[0];
            if (first.To != _nearestTo || first.Walk.Metres < _nearest)
            {
                Reach(course);
                return false;
            }
            return first.Walk.Metres > _nearest + Strayed;
        }

        private void Reach(Course course)
        {
            if (course.Legs.Count > 0)
            {
                _nearestTo = course.Legs[0].To;
                _nearest = course.Legs[0].Walk.Metres;
            }
        }

        private Ways On(Level level)
        {
            if (_ways == null || !ReferenceEquals(level, _level))
            {
                _ways = new Ways(_ground, level);
                _level = level;
                _errand = null;
            }
            return _ways;
        }

        private static IEnumerable<(Vector3 from, Vector3 to, bool bothHands)> Pairs(Scene scene, Level level)
        {
            foreach (var door in level.Doors)
            {
                yield return (level.Ship, door.Outside, false);
                yield return (door.Outside, level.Ship, false);
                yield return (door.Outside, level.Ship, true);
                foreach (var thing in scene.Things)
                {
                    yield return (door.Inside, thing.At, false);
                    yield return (thing.At, door.Inside, thing.Piece.BothHands);
                }
            }
            foreach (var thing in scene.Things)
            {
                foreach (var other in scene.Things.Where(o => o != thing))
                {
                    yield return (thing.At, other.At, false);
                }
            }
        }

        private Errand Choose(Scene scene, Level level, Ways ways)
        {
            var doors = level.Doors;
            if (doors.Count == 0)
            {
                return new Errand(null, new Thing[0], 0);
            }
            // A piece that takes both hands is only worth fetching where a way home without most ladders leads from it.
            var things = scene.Things.Where(t => !t.Piece.BothHands || doors.Any(d => GetsHome(t, d))).ToList();
            // What is carried outside goes aboard first; the day is planned from there.
            var bringsLoad = !scene.Inside && !scene.Aboard && scene.Carrying;
            var between = new float[things.Count, things.Count];
            var doorToPiece = new float[doors.Count, things.Count];
            var pieceToDoor = new float[things.Count, doors.Count];
            for (var i = 0; i < things.Count; i++)
            {
                for (var j = 0; j < things.Count; j++)
                {
                    between[i, j] = i == j ? 0 : ways.Known(things[i].At, things[j].At, false);
                }
                for (var d = 0; d < doors.Count; d++)
                {
                    doorToPiece[d, i] = ways.Known(doors[d].Inside, things[i].At, false);
                    pieceToDoor[i, d] = !things[i].Piece.BothHands || GetsHome(things[i], doors[d])
                        ? ways.Known(things[i].At, doors[d].Inside, things[i].Piece.BothHands)
                        : float.PositiveInfinity;
                }
            }
            // The planner counts one way for ship and door; going back can take another.
            var shipToDoor = doors
                .Select(d => Math.Max(ways.Known(level.Ship, d.Outside, false), ways.Known(d.Outside, level.Ship, false)))
                .ToArray();
            var map = new DayMap(things.Select(t => t.Piece).ToList(), between, doorToPiece, pieceToDoor, shipToDoor);
            var secondsToShip = bringsLoad
                ? (ways.Cost(scene.Me, level.Ship, scene.HoldsBothHands) * (1 + scene.Weight) / _pace.MetresPerSecond) + _pace.SecondsAtShip
                : 0;
            var standing = new Standing
            {
                Inside = scene.Inside,
                ToPiece = scene.Inside ? things.Select(t => ways.Cost(scene.Me, t.At, scene.HoldsBothHands)).ToArray() : new float[0],
                ToDoor = bringsLoad ? shipToDoor : doors.Select(d => ways.Cost(scene.Me, scene.Inside ? d.Inside : d.Outside, scene.HoldsBothHands)).ToArray(),
                FreeHands = scene.FreeHands,
                Carrying = scene.Carrying,
                HoldsBothHands = scene.HoldsBothHands,
                Weight = scene.Weight,
                SecondsLeft = scene.SecondsLeft - secondsToShip,
            };
            var pace = new Pace
            {
                Hands = scene.Hands,
                MetresPerSecond = _pace.MetresPerSecond,
                SecondsPerPiece = _pace.SecondsPerPiece,
                SecondsPerDoor = _pace.SecondsPerDoor,
                SecondsAtShip = _pace.SecondsAtShip,
            };
            var day = DayPlanner.Plan(map, standing, pace);
            var trip = day.Trips.FirstOrDefault();
            if (trip == null || bringsLoad)
            {
                return new Errand(null, new Thing[0], day.Value);
            }
            return new Errand(trip.Door == null ? null : doors[trip.Door.Value], trip.Pieces.Select(i => things[i]).ToList(), day.Value);

            bool GetsHome(Thing thing, DoorPair door)
            {
                return !float.IsInfinity(ways.Known(thing.At, door.Inside, true)) && !float.IsInfinity(ways.Known(door.Outside, level.Ship, true));
            }
        }
    }
}
