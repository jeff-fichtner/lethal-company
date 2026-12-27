using System.Collections.Generic;
using System.Numerics;
using Live.Tools.Thinking;
using Route.Planner.Thinking;

namespace Route.Guide.Thinking
{
    /// <summary>The map one can walk on.</summary>
    public interface IGround
    {
        /// <summary>The corners of the shortest way, or null where none leads.</summary>
        /// <param name="bothHands">Whether the player carries a piece that takes both hands, which most ladders don't allow.</param>
        IReadOnlyList<Vector3>? Way(Vector3 from, Vector3 to, bool bothHands);
    }

    /// <summary>An entrance: the place in front of it outside, and the one behind it inside.</summary>
    public sealed class DoorPair
    {
        public DoorPair(int number, Vector3 outside, Vector3 inside)
        {
            Number = number;
            Outside = outside;
            Inside = inside;
        }

        /// <summary>0 is the main entrance, the others are fire exits.</summary>
        public int Number { get; }

        public Vector3 Outside { get; }

        public Vector3 Inside { get; }
    }

    /// <summary>The mineshaft's elevator: where one gets on and off.</summary>
    public sealed class Lift
    {
        public Lift(Vector3 top, Vector3 bottom)
        {
            Top = top;
            Bottom = bottom;
        }

        public Vector3 Top { get; }

        public Vector3 Bottom { get; }
    }

    /// <summary>What stays put for a while. A new one is made when a way opens or closes, and everything is measured anew.</summary>
    public sealed class Level
    {
        public Level(Vector3 ship, IReadOnlyList<DoorPair> doors, Lift? lift, IReadOnlyList<Danger> dangers, IReadOnlyList<Vector3> places)
        {
            Ship = ship;
            Doors = doors;
            Lift = lift;
            Dangers = dangers;
            Places = places;
        }

        public Vector3 Ship { get; }

        public IReadOnlyList<DoorPair> Doors { get; }

        public Lift? Lift { get; }

        public IReadOnlyList<Danger> Dangers { get; }

        /// <summary>Places all over the facility, which a way around a danger can lead through.</summary>
        public IReadOnlyList<Vector3> Places { get; }
    }

    /// <summary>A piece of scrap lying in the facility.</summary>
    public sealed class Thing
    {
        public Thing(int id, Vector3 at, Piece piece)
        {
            Id = id;
            At = at;
            Piece = piece;
        }

        public int Id { get; }

        public Vector3 At { get; }

        public Piece Piece { get; }
    }

    /// <summary>The player and the scrap at one moment.</summary>
    public sealed class Scene
    {
        public Vector3 Me { get; set; }

        public bool Inside { get; set; }

        public bool Aboard { get; set; }

        public IReadOnlyList<Thing> Things { get; set; } = new Thing[0];

        /// <summary>Hands for scrap with none in them: tools the player carries take some.</summary>
        public int Hands { get; set; }

        public int FreeHands { get; set; }

        public bool Carrying { get; set; }

        public bool HoldsBothHands { get; set; }

        /// <summary>What everything carried adds, where 1 halves the speed.</summary>
        public float Weight { get; set; }

        /// <summary>Until the player means to be aboard.</summary>
        public float SecondsLeft { get; set; }
    }
}
