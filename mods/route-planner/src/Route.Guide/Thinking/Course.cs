using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Route.Planner.Thinking;

namespace Route.Guide.Thinking
{
    public enum Stop
    {
        Scrap,
        WayIn,
        WayOut,
        Lift,
        Ship,
    }

    /// <summary>The walk to one stop of the course.</summary>
    public sealed class Leg
    {
        public Leg(Stop to, Walk walk, Thing? thing = null, DoorPair? door = null)
        {
            To = to;
            Walk = walk;
            Thing = thing;
            Door = door;
        }

        public Stop To { get; }

        public Walk Walk { get; }

        public Thing? Thing { get; }

        public DoorPair? Door { get; }
    }

    /// <summary>What a plan sends the player out for: which door, which pieces in which order, and then the ship.</summary>
    public sealed class Errand
    {
        public Errand(DoorPair? door, IReadOnlyList<Thing> things, int value)
        {
            Door = door;
            Things = things;
            Value = value;
        }

        public DoorPair? Door { get; }

        public IReadOnlyList<Thing> Things { get; }

        /// <summary>What still fits in the day, the trips after this one included.</summary>
        public int Value { get; }
    }

    /// <summary>The way from where the player stands to every stop of the errand and back to the ship.</summary>
    public sealed class Course
    {
        public Course(IReadOnlyList<Leg> legs, float seconds, Errand errand)
        {
            Legs = legs;
            Seconds = seconds;
            Errand = errand;
        }

        /// <summary>None when the player is aboard and nothing more is to be fetched.</summary>
        public IReadOnlyList<Leg> Legs { get; }

        public float Seconds { get; }

        public Errand Errand { get; }

        /// <summary>The course of an errand, or null when no way leads from here, as in the middle of a jump or in the elevator.</summary>
        public static Course? Of(Errand errand, Scene scene, Level level, Ways ways, Pace pace)
        {
            if (scene.Aboard && errand.Things.Count == 0)
            {
                return new Course(new Leg[0], 0, errand);
            }
            // Outside, the hands are empty by the time the errand starts, as the planner takes them to be.
            var weight = scene.Inside || errand.Things.Count == 0 ? scene.Weight : 0;
            var bothHands = (scene.Inside || errand.Things.Count == 0) && scene.HoldsBothHands;
            var maker = new Maker(scene.Me, weight, bothHands, ways, pace);
            var inside = scene.Inside;
            if (!inside && errand.Things.Count > 0)
            {
                var door = errand.Door ?? throw new ArgumentException("An errand from outside names the door to go in by", nameof(errand));
                maker.Go(Stop.WayIn, door.Outside, door: door);
                maker.Through(door.Inside);
                inside = true;
            }
            foreach (var thing in errand.Things)
            {
                maker.Go(Stop.Scrap, thing.At, thing);
                maker.Take(thing);
            }
            if (inside)
            {
                var exit = level.Doors
                    .OrderBy(d => ways.Cost(maker.At, d.Inside, maker.BothHands) + ways.Known(d.Outside, level.Ship, maker.BothHands))
                    .FirstOrDefault();
                if (exit == null)
                {
                    return null;
                }
                maker.Go(Stop.WayOut, exit.Inside, door: exit);
                maker.Through(exit.Outside);
            }
            maker.Go(Stop.Ship, level.Ship);
            return maker.Failed ? null : new Course(maker.Legs, maker.Seconds, errand);
        }

        private sealed class Maker
        {
            private readonly Ways _ways;
            private readonly Pace _pace;
            private float _weight;

            public Maker(Vector3 at, float weight, bool bothHands, Ways ways, Pace pace)
            {
                BothHands = bothHands;
                _ways = ways;
                _pace = pace;
                At = at;
                _weight = weight;
            }

            public List<Leg> Legs { get; } = new List<Leg>();

            public Vector3 At { get; private set; }

            /// <summary>Whether a piece that takes both hands is carried from here on.</summary>
            public bool BothHands { get; private set; }

            public float Seconds { get; private set; }

            public bool Failed { get; private set; }

            public void Go(Stop to, Vector3 place, Thing? thing = null, DoorPair? door = null)
            {
                // Only the first walk starts at the player, who moves.
                var walks = Failed ? null : Legs.Count == 0 ? _ways.Find(At, place, BothHands) : _ways.Kept(At, place, BothHands);
                if (walks == null)
                {
                    Failed = true;
                    return;
                }
                if (walks.Count == 2)
                {
                    Legs.Add(new Leg(Stop.Lift, walks[0]));
                }
                Legs.Add(new Leg(to, walks[walks.Count - 1], thing, door));
                var metres = walks.Sum(w => w.Metres) + (walks.Count == 2 ? Ways.LiftRide : 0);
                Seconds += metres * (1 + _weight) / _pace.MetresPerSecond;
                At = place;
            }

            public void Take(Thing thing)
            {
                _weight += thing.Piece.Weight;
                BothHands |= thing.Piece.BothHands;
                Seconds += _pace.SecondsPerPiece;
            }

            public void Through(Vector3 otherSide)
            {
                At = otherSide;
                Seconds += _pace.SecondsPerDoor;
            }
        }
    }
}
