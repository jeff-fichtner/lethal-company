#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Live.Tools.Thinking
{
    /// <summary>What the game looks like at one moment, as far as a change in it is worth telling.</summary>
    public sealed class Glance
    {
        /// <summary>orbit, landing, landed or leaving.</summary>
        public string Phase { get; set; } = "";

        public string Moon { get; set; } = "";

        public string Weather { get; set; } = "";

        /// <summary>The full hour the clock shows, or null in orbit.</summary>
        public int? Hour { get; set; }

        public bool Alive { get; set; }

        public int Health { get; set; }

        /// <summary>ship, outside or inside.</summary>
        public string Area { get; set; } = "";

        /// <summary>What the player carries, by the item's number in the game.</summary>
        public IReadOnlyDictionary<int, string> Carried { get; set; } = new Dictionary<int, string>();

        /// <summary>The monsters near the player, by their number in the game.</summary>
        public IReadOnlyDictionary<int, Monster> Monsters { get; set; } = new Dictionary<int, Monster>();

        /// <summary>The other players alive, by name.</summary>
        public IReadOnlyCollection<string> Crew { get; set; } = new string[0];

        public int ShipScrap { get; set; }

        public int Credits { get; set; }

        public int Quota { get; set; }

        public int Sold { get; set; }

        public int QuotasDone { get; set; }

        public int DaysLeft { get; set; }
    }

    public readonly struct Monster
    {
        public Monster(string name, bool hunting)
        {
            Name = name;
            Hunting = hunting;
        }

        public string Name { get; }

        /// <summary>It is after the player.</summary>
        public bool Hunting { get; }
    }

    /// <summary>Something that happened between two glances.</summary>
    public readonly struct Happening
    {
        public Happening(string kind, string what)
        {
            Kind = kind;
            What = what;
        }

        public string Kind { get; }

        public string What { get; }
    }

    public static class Happenings
    {
        /// <summary>The kinds, for the caller to choose from.</summary>
        public static readonly string[] Kinds = { "phase", "hour", "place", "item", "health", "death", "monster", "crew", "ship", "money", "quota" };

        /// <summary>What changed, the gravest first.</summary>
        public static IEnumerable<Happening> Between(Glance before, Glance now)
        {
            if (before.Alive && !now.Alive)
            {
                yield return new Happening("death", $"The player died, {before.Area}, with {Listed(before.Carried.Values)}");
            }
            else if (!before.Alive && now.Alive)
            {
                yield return new Happening("health", "The player is alive again");
            }
            else if (now.Health != before.Health)
            {
                yield return new Happening("health", $"Health {before.Health} -> {now.Health}");
            }
            foreach (var monster in Monsters(before, now))
            {
                yield return monster;
            }
            foreach (var name in before.Crew.Except(now.Crew))
            {
                yield return new Happening("crew", $"{name} died or left");
            }
            foreach (var name in now.Crew.Except(before.Crew))
            {
                yield return new Happening("crew", $"{name} is here");
            }
            if (now.Phase != before.Phase || now.Moon != before.Moon)
            {
                yield return new Happening("phase", $"{now.Phase} {(now.Phase == "orbit" ? "over" : now.Phase == "leaving" ? "from" : "on")} {now.Moon}, weather {now.Weather}, {now.DaysLeft} days left");
            }
            if (now.Alive && before.Alive)
            {
                if (now.Area != before.Area)
                {
                    yield return new Happening("place", $"{before.Area} -> {now.Area}");
                }
                foreach (var item in now.Carried.Where(i => !before.Carried.ContainsKey(i.Key)))
                {
                    yield return new Happening("item", $"Took {item.Value}");
                }
                foreach (var item in before.Carried.Where(i => !now.Carried.ContainsKey(i.Key)))
                {
                    yield return new Happening("item", $"Let go of {item.Value}, {now.Area}");
                }
            }
            if (now.ShipScrap != before.ShipScrap)
            {
                yield return new Happening("ship", $"Scrap aboard {before.ShipScrap} -> {now.ShipScrap}");
            }
            if (now.Credits != before.Credits)
            {
                yield return new Happening("money", $"Credits {before.Credits} -> {now.Credits}");
            }
            if (now.QuotasDone > before.QuotasDone)
            {
                yield return new Happening("quota", $"Quota {now.QuotasDone} met; the next is {now.Quota}");
            }
            else if (now.QuotasDone < before.QuotasDone)
            {
                yield return new Happening("quota", $"Fired after {before.QuotasDone} quotas; the first is {now.Quota}");
            }
            else if (now.Sold != before.Sold || now.Quota != before.Quota)
            {
                yield return new Happening("quota", $"Sold {now.Sold} of {now.Quota}");
            }
            if (now.Hour != null && now.Hour != before.Hour)
            {
                yield return new Happening("hour", $"{now.Hour:00}:00");
            }
        }

        private static IEnumerable<Happening> Monsters(Glance before, Glance now)
        {
            foreach (var (number, monster) in now.Monsters.Select(m => (m.Key, m.Value)))
            {
                var known = before.Monsters.TryGetValue(number, out var was);
                if (monster.Hunting && !(known && was.Hunting))
                {
                    yield return new Happening("monster", $"{monster.Name} is after the player");
                }
                else if (!known)
                {
                    yield return new Happening("monster", $"{monster.Name} is near");
                }
                else if (was.Hunting && !monster.Hunting)
                {
                    yield return new Happening("monster", $"{monster.Name} gave up");
                }
            }
            foreach (var gone in before.Monsters.Where(m => !now.Monsters.ContainsKey(m.Key)))
            {
                yield return new Happening("monster", $"{gone.Value.Name} is gone");
            }
        }

        private static string Listed(IEnumerable<string> items)
        {
            var text = string.Join(", ", items);
            return text == "" ? "nothing" : text;
        }
    }

    /// <summary>What happened so far, numbered, for a caller to read on from where it stopped.</summary>
    public sealed class Feed
    {
        public const int Kept = 500;

        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>The number of the newest entry; 0 before the first.</summary>
        public int Latest { get; private set; }

        public void Add(Happening happening, string clock)
        {
            _entries.Add(new Entry(++Latest, clock, happening.Kind, happening.What));
            if (_entries.Count > Kept)
            {
                _entries.RemoveAt(0);
            }
        }

        /// <summary>Everything after a number. One from before these tools were loaded anew is higher than any here, and gets everything.</summary>
        public IReadOnlyList<Entry> After(int number, IReadOnlyCollection<string>? kinds = null)
        {
            var from = number > Latest ? 0 : number;
            return _entries.Where(e => e.Number > from && (kinds == null || kinds.Contains(e.Kind))).ToList();
        }

        /// <summary>How many entries after a number are no longer kept.</summary>
        public int Lost(int number)
        {
            var from = number > Latest ? 0 : number;
            return Math.Max(0, Latest - _entries.Count - from);
        }

        public sealed class Entry
        {
            public Entry(int number, string clock, string kind, string what)
            {
                Number = number;
                Clock = clock;
                Kind = kind;
                What = what;
            }

            public int Number { get; }

            public string Clock { get; }

            public string Kind { get; }

            public string What { get; }
        }
    }
}
