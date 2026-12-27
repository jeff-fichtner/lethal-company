using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>What to do about a monster in sight or hearing.</summary>
    public enum Answer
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
    }

    /// <summary>How each monster behaves, as every player learns it over some games. Names are the game's own.</summary>
    public static class Nature
    {
        /// <param name="doing">The behaviour one sees or hears; 0 is at rest.</param>
        /// <returns>What to do, within which distance, and how far ways keep from it.</returns>
        public static (Answer answer, float within, float berth) Of(string name, int doing)
        {
            switch (name)
            {
                case "Spring": return (Answer.Stare, 18, 6);
                case "Flowerman": return (Answer.Glance, 14, 7);
                case "Crawler": return (Answer.Leave, 22, 12);
                case "Bunker Spider": return (Answer.Leave, doing == 2 ? 16 : 6, 8);
                case "Centipede": return (Answer.Leave, doing > 1 ? 10 : 0, 4);
                case "Hoarding bug": return (Answer.Leave, doing == 2 ? 14 : 0, 3);
                case "Puffer": return (Answer.Avoid, 0, 5);
                case "Blob": return (Answer.Avoid, 0, 5);
                case "Jester": return (Answer.Leave, doing > 0 ? 200 : 0, 8);
                case "Girl": return (Answer.Leave, 60, 0);
                case "Nutcracker": return doing == 1 ? (Answer.Freeze, 20, 12) : (Answer.Leave, doing == 2 ? 30 : 12, 12);
                case "Butler": return (Answer.Leave, doing == 2 ? 25 : 0, 8);
                case "Butler Bees": return (Answer.Leave, 15, 10);
                case "Masked": return (Answer.Leave, 25, 12);
                case "Clay Surgeon": return (Answer.Leave, 14, 8);
                case "Maneater": return (Answer.Leave, doing > 0 ? 40 : 0, 8);
                case "MouthDog": return (Answer.Hush, 28, 14);
                case "ForestGiant": return (Answer.Leave, 45, 40);
                case "Baboon hawk": return (Answer.Avoid, 0, 14);
                case "Earth Leviathan": return (Answer.Avoid, 0, 18);
                case "RadMech": return (Answer.Leave, 45, 40);
                case "Red Locust Bees": return (Answer.Avoid, 0, 14);
                case "Bush Wolf": return (Answer.Leave, 15, 15);
                case "GiantKiwi": return (Answer.Leave, doing > 0 ? 30 : 0, 15);
                case "Docile Locust Bees":
                case "Manticoil":
                    return (Answer.Avoid, 0, 0);
                default: return (Answer.Avoid, 0, 6);
            }
        }

        /// <summary>What ways keep clear of: a monster's berth or the reach of a trap.</summary>
        public static Danger? Danger(Thing thing)
        {
            if (thing.Sort == Sort.Trap)
            {
                switch (thing.Name)
                {
                    case "mine": return new Danger(thing.Name, thing.Place, 1.9f, 60);
                    case "spikes": return new Danger(thing.Name, thing.Place, 2.2f, 60);
                    default: return new Danger(thing.Name, thing.Place, 10, 10);
                }
            }
            if (thing.Sort != Sort.Monster)
            {
                return null;
            }
            var berth = Of(thing.Name, thing.Doing).berth;
            return berth > 0 ? new Danger(thing.Name, thing.Place, berth, 6) : (Danger?)null;
        }
    }
}
