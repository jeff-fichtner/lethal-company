using System.Collections.Generic;

namespace Route.Planner.Thinking
{
    /// <summary>A piece of scrap as the planner sees it.</summary>
    public sealed class Piece
    {
        public Piece(string name, int value, float weight, bool bothHands)
        {
            Name = name;
            Value = value;
            Weight = weight;
            BothHands = bothHands;
        }

        public string Name { get; }

        public int Value { get; }

        /// <summary>What it adds to the carrier's weight, where 1 halves the speed.</summary>
        public float Weight { get; }

        public bool BothHands { get; }
    }

    /// <summary>
    /// How far everything is apart, in metres of walking; infinity where no way leads. Doors are the pairs of an
    /// outside and an inside entrance.
    /// </summary>
    public sealed class DayMap
    {
        public DayMap(IReadOnlyList<Piece> pieces, float[,] between, float[,] doorToPiece, float[,] pieceToDoor, float[] shipToDoor)
        {
            Pieces = pieces;
            Between = between;
            DoorToPiece = doorToPiece;
            PieceToDoor = pieceToDoor;
            ShipToDoor = shipToDoor;
        }

        public IReadOnlyList<Piece> Pieces { get; }

        public float[,] Between { get; }

        public float[,] DoorToPiece { get; }

        public float[,] PieceToDoor { get; }

        public float[] ShipToDoor { get; }

        public int Doors => ShipToDoor.Length;
    }

    /// <summary>Where the carrier stands now and what it can still take.</summary>
    public sealed class Standing
    {
        /// <summary>Inside, the doors are reached from within; outside, the hands are empty.</summary>
        public bool Inside { get; set; }

        public float[] ToPiece { get; set; } = new float[0];

        public float[] ToDoor { get; set; } = new float[0];

        public int FreeHands { get; set; }

        public bool Carrying { get; set; }

        public bool HoldsBothHands { get; set; }

        public float Weight { get; set; }

        public float SecondsLeft { get; set; }
    }

    /// <summary>The carrier's pace and what its stops cost.</summary>
    public sealed class Pace
    {
        public int Hands { get; set; }

        public float MetresPerSecond { get; set; }

        public float SecondsPerPiece { get; set; }

        public float SecondsPerDoor { get; set; }

        /// <summary>From stepping aboard with a load until setting out again.</summary>
        public float SecondsAtShip { get; set; }

        /// <summary>
        /// The game lets nobody take anything more with a two-handed piece in hand. The bots put it down for a small
        /// one and take it up again; for a player it is the last piece of a load.
        /// </summary>
        public bool SwapsBothHanded { get; set; }
    }
}
