using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>What to do about a monster in sight or hearing.</summary>
    public enum Response
    {
        /// <summary>Go on, on a way that keeps clear of it.</summary>
        Avoid,

        /// <summary>Get out of the building, or into the ship.</summary>
        Leave,

        /// <summary>Keep the eyes on it and back away: it moves only unseen.</summary>
        Stare,

        /// <summary>Look at it once, so that it retreats, then keep away.</summary>
        Glance,

        /// <summary>It sees only what moves.</summary>
        Freeze,

        /// <summary>It is blind and hears: walk ducked.</summary>
        Hush,

        /// <summary>Slow, and deadly to touch: step out of its way, stay in the building.</summary>
        StepAway,
    }

    /// <summary>How each monster behaves, as every player learns it over some games. Names are the game's own.</summary>
    public static class Nature
    {
        /// <param name="doing">The behaviour one sees or hears; 0 is at rest.</param>
        /// <returns>What to do, within which distance, and how far ways keep from it.</returns>
        public static (Response answer, float within, float berth) Of(string name, int doing)
        {
            switch (name)
            {
                case "Spring": return (Response.Stare, 18, 6);
                case "Flowerman": return (Response.Glance, 14, 7);
                case "Crawler": return (Response.Leave, 22, 12);
                case "Bunker Spider": return (Response.Leave, doing == 2 ? 16 : 6, 8);
                case "Centipede": return (Response.Leave, doing > 1 ? 10 : 0, 4);
                case "Hoarding bug": return (Response.Leave, doing == 2 ? 14 : 0, 3);
                case "Puffer": return (Response.Avoid, 0, 5);
                case "Blob": return (Response.StepAway, 9, 9);
                case "Jester": return (Response.Leave, doing > 0 ? 200 : 0, 8);
                case "Girl": return (Response.Leave, 60, 0);
                case "Nutcracker": return doing == 1 ? (Response.Freeze, 20, 12) : (Response.Leave, doing == 2 ? 30 : 12, 12);
                case "Butler": return (Response.Leave, doing == 2 ? 25 : 0, 8);
                case "Butler Bees": return (Response.Leave, 15, 10);
                case "Masked": return (Response.Leave, 25, 12);
                case "Clay Surgeon": return (Response.Leave, 14, 8);
                case "Maneater": return (Response.Leave, doing > 0 ? 40 : 0, 8);
                case "MouthDog": return (Response.Hush, 28, 14);
                case "ForestGiant": return (Response.Leave, 45, 40);
                case "Baboon hawk": return (Response.Avoid, 0, 14);
                case "Earth Leviathan": return (Response.Avoid, 0, 18);
                case "RadMech": return (Response.Leave, 45, 40);
                case "Red Locust Bees": return (Response.Avoid, 0, 14);
                case "Bush Wolf": return (Response.Leave, 15, 15);
                case "GiantKiwi": return (Response.Leave, doing > 0 ? 30 : 0, 15);
                case "Docile Locust Bees":
                case "Manticoil":
                    return (Response.Avoid, 0, 0);
                default: return (Response.Avoid, 0, 6);
            }
        }

        /// <summary>What a piece brings whose worth the scan doesn't tell: the building's one Apparatus is always the same.</summary>
        public static int? Price(string piece)
        {
            return piece == "Apparatus" ? 80 : (int?)null;
        }

        /// <summary>What ways keep clear of: a monster's berth or the reach of a trap.</summary>
        public static Danger? Danger(Thing thing)
        {
            if (thing.Sort == Sort.Trap)
            {
                switch (thing.Name)
                {
                    case "mine": return new Danger(thing.Name, thing.Place, 1.9f, 60);
                    // Its plate is a square of 4.3 m.
                    case "spikes": return new Danger(thing.Name, thing.Place, 3.1f, 60);
                    default: return new Danger(thing.Name, thing.Place, thing.Covers == null ? 10 : 30, 40, covers: thing.Covers);
                }
            }
            if (thing.Sort != Sort.Monster)
            {
                return null;
            }
            var (answer, _, berth) = Of(thing.Name, thing.Doing);
            return berth > 0 ? new Danger(thing.Name, thing.Place, berth, answer == Response.StepAway ? 60 : 6, walks: true) : (Danger?)null;
        }

        /// <summary>What a piece counts for: what a scan told, else what one expects.</summary>
        public static int Worth(Thing piece)
        {
            return piece.Worth ?? Price(piece.Name) ?? Unscanned;
        }

        // What a piece nobody scanned is likely worth.
        public const int Unscanned = 35;
    }
}
