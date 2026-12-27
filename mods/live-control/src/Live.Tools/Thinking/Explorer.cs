using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>How it is with the player: what anyone feels of their own body and reads off their own screen.</summary>
    public sealed class Self
    {
        public Vector3 Place { get; set; }

        /// <summary>Inside the building: outside, the moon's ground is common knowledge.</summary>
        public bool Inside { get; set; }

        public int Health { get; set; } = 100;

        public int FreeSlots { get; set; } = 4;

        public bool BothHands { get; set; }

        /// <summary>1 is empty-handed; the game slows one down by it.</summary>
        public float Weight { get; set; } = 1;

        public int Carried { get; set; }

        /// <summary>The day, 0 to 1: read off the clock, or counted on since it was last in view.</summary>
        public float DayPart { get; set; }

        /// <summary>How much of a day one walked metre takes.</summary>
        public float DayPerMetre { get; set; } = 1f / 3000;

        /// <summary>The walk between this building's door and the ship, in metres.</summary>
        public float DoorToShip { get; set; } = 120;

        /// <summary>When the player means to be aboard.</summary>
        public float Aboard { get; set; } = 0.62f;

        public float Now { get; set; }
    }

    public enum Deed
    {
        Take,
        Explore,
        OpenDoor,
        Ride,
        GoOut,
        Hide,
        Stare,
        Glance,
        Freeze,
        StandStill,
    }

    public sealed class Act
    {
        public Act(Deed deed, string why, Thing? thing = null, Vector3? place = null)
        {
            Deed = deed;
            Why = why;
            Thing = thing;
            Place = place;
        }

        public Deed Deed { get; }

        public string Why { get; }

        public Thing? Thing { get; }

        public Vector3? Place { get; }

        public override string ToString()
        {
            return $"{Deed}{(Thing == null ? "" : $" {Thing.Name}")}: {Why}";
        }
    }

    /// <summary>
    /// Decides what to do next inside the building, from what is known and how the player is, and from nothing else:
    /// it has no other way to the game.
    /// </summary>
    public static class Explorer
    {
        // As long as a monster last noticed is still taken to be about.
        private const float Wary = 25f;

        // Below this one more bite or fall may be the last.
        private const int Hurt = 45;

        // Heavier than this, it goes home.
        private const float Laden = 1.75f;

        // What a piece nobody scanned is likely worth.
        private const int Unscanned = 35;

        // Danger on a way, counted as metres, from which on it isn't taken.
        private const float Deadly = 100;

        // Later than this in the day, waiting is as deadly.
        private const float LastChance = 0.8f;

        // As near as something slow is let come before one goes around it.
        private const float Lured = 7;

        // Metres worth walking past an opening of one place for a wide one.
        private const float Corner = 60f;

        /// <summary>The danger to deal with now, or null when the errand can go on.</summary>
        public static Act? Alarm(Known known, Self self)
        {
            var near = known.Of(Sort.Monster)
                .Where(m => m.At > self.Now - 4)
                .Select(m => (monster: m, nature: Nature.Of(m.Name, m.Doing), far: Vector3.Distance(m.Place, self.Place)))
                .Where(m => m.far < m.nature.within)
                .OrderBy(m => m.nature.answer == Response.Stare && !m.monster.Heard ? 0 : 1)
                .ThenBy(m => m.far);
            foreach (var (monster, nature, far) in near)
            {
                var why = $"{monster.Name} {(monster.Heard ? "heard" : "seen")} {far:0} m away, doing {monster.Doing}";
                switch (nature.answer)
                {
                    case Response.Stare when !monster.Heard: return new Act(Deed.Stare, why, monster);
                    case Response.Glance when !monster.Heard: return new Act(Deed.Glance, why, monster);
                    case Response.Freeze when !monster.Heard: return new Act(Deed.Freeze, why, monster);
                    case Response.StepAway: return Hide(known, self, monster, why);
                    case Response.Leave: return Out(known, self, why) ?? Hide(known, self, monster, why);
                }
            }
            return null;
        }

        public static Act Next(Known known, Self self)
        {
            var alarm = Alarm(known, self);
            if (alarm != null)
            {
                return alarm;
            }
            var dangers = Dangers(known, self.Now);
            var ground = known.Ground.From(self.Place, self.BothHands, dangers);
            var home = known.Of(Sort.Exit)
                .Where(e => ground.To(e.Place) != null)
                .OrderBy(e => ground.To(e.Place))
                .Select(e => ground.Walk(e.Place))
                .FirstOrDefault();
            // Metres one can still walk before one has to be at the ship, the load slowing the way home.
            var left = ((self.Aboard - self.DayPart) / self.DayPerMetre) - (((home ?? 60) + self.DoorToShip) * self.Weight);
            if (left <= 0)
            {
                return Out(known, self, "it is time to go back") ?? Look(known, self, ground, float.PositiveInfinity) ?? Lost();
            }
            if (self.Health < Hurt)
            {
                return Out(known, self, $"only {self.Health} health") ?? Look(known, self, ground, float.PositiveInfinity) ?? Lost();
            }
            if (self.FreeSlots == 0 || self.BothHands || self.Weight > Laden)
            {
                return Out(known, self, "it can't carry more") ?? Look(known, self, ground, float.PositiveInfinity) ?? Lost();
            }
            var opening = Look(known, self, ground, left / 2);
            var piece = known.Of(Sort.Scrap)
                .Where(s => !known.GivenUp(s.Id) && !Guarded(known, s, self.Now))
                .Select(s => (thing: s, metres: ground.To(s.Place)))
                .Where(s => s.metres < left / 2 && !Barred(ground, s.thing.Place))
                // A piece for both hands ends the round, so it comes last.
                .Select(s => (s.thing, score: ((s.metres ?? 0) + (s.thing.TwoHanded ? 60 : 0)) / MathF.Sqrt(s.thing.Worth ?? Unscanned)))
                .OrderBy(s => s.score)
                .Select(s => s.thing)
                .FirstOrDefault();
            if (piece != null && !(piece.TwoHanded && opening != null))
            {
                return new Act(Deed.Take, piece.Worth == null ? "not scanned" : $"worth {piece.Worth}", piece);
            }
            if (opening != null)
            {
                return opening;
            }
            if (piece != null)
            {
                return new Act(Deed.Take, "the last piece of the round", piece);
            }
            return Out(known, self, "nothing more to find") ?? Lost();
        }

        public static List<Danger> Dangers(Known known, float now)
        {
            return known.Things
                .Where(t => t.Sort == Sort.Trap || t.At > now - Wary)
                .Select(Nature.Danger)
                .Where(d => d != null)
                .Select(d => d!.Value)
                .ToList();
        }

        private static Act? Look(Known known, Self self, KnownGround.Distances ground, float most)
        {
            var openings = known.Ground.Openings()
                .Select(o => (place: o.place, metres: ground.To(o.place), size: (float)o.size, door: (Thing?)null))
                .Concat(known.Of(Sort.Door)
                    .Where(d => d.Doing == 0 && !known.GivenUp(d.Id))
                    .Select(d => (place: d.Place, metres: ground.To(d.Place), size: 8f, door: (Thing?)d)))
                .Concat(known.Of(Sort.Lift)
                    .Where(l => !known.GivenUp(l.Id))
                    .Select(l => (place: l.Place, metres: ground.To(l.Place), size: 1f, door: (Thing?)l)))
                .Where(o => o.metres < most && !Barred(ground, o.place))
                // Wide openings lead on, small ones are mostly corners of a room already seen; the nearest first keeps the way short.
                // Another floor comes once this one is done.
                .OrderBy(o => o.door?.Sort == Sort.Lift)
                .ThenBy(o => o.metres + (Corner / o.size))
                .ToList();
            if (openings.Count == 0)
            {
                return null;
            }
            var (place, metres, size, door) = openings[0];
            if (door != null)
            {
                return new Act(door.Sort == Sort.Lift ? Deed.Ride : Deed.OpenDoor, $"{metres:0} m away", door, place);
            }
            return new Act(Deed.Explore, $"{metres:0} m away, {openings.Count} openings left", null, place);
        }

        /// <summary>Whether every way there leads through something deadly.</summary>
        private static bool Barred(KnownGround.Distances ground, Vector3 place)
        {
            return ground.To(place) - ground.Walk(place) > Deadly;
        }

        private static Act? Out(Known known, Self self, string why)
        {
            var ground = known.Ground.From(self.Place, self.BothHands, Dangers(known, self.Now));
            var exit = known.Of(Sort.Exit)
                .Select(e => (thing: e, metres: ground.To(e.Place)))
                .Where(e => e.metres != null)
                .OrderBy(e => e.metres)
                .Select(e => e.thing)
                .FirstOrDefault();
            if (exit != null && Barred(ground, exit.Place) && self.DayPart < LastChance)
            {
                // It comes slowly after one: from far back in the building it leaves the way free.
                var bar = known.Of(Sort.Monster)
                    .Where(m => m.At > self.Now - Wary && Nature.Of(m.Name, m.Doing).answer == Response.StepAway)
                    .OrderBy(m => Vector3.Distance(m.Place, self.Place))
                    .FirstOrDefault();
                if (bar != null)
                {
                    return Vector3.Distance(bar.Place, self.Place) < Lured
                        ? Hide(known, self, bar, $"{why}, {bar.Name} in the way")
                        : new Act(Deed.StandStill, $"{why}, waits for {bar.Name} to come nearer");
                }
            }
            if (exit != null)
            {
                return new Act(Deed.GoOut, why, exit);
            }
            var lift = known.Of(Sort.Lift).FirstOrDefault(l => ground.To(l.Place) != null);
            return lift == null ? null : new Act(Deed.Ride, why, lift, lift.Place);
        }

        private static Act Hide(Known known, Self self, Thing from, string why)
        {
            var ground = known.Ground.From(self.Place, self.BothHands, Dangers(known, self.Now));
            var place = ground.All()
                .Where(p => p.metres < 60)
                .OrderByDescending(p => Vector3.Distance(p.place, from.Place) - (p.metres * 0.05f))
                .Select(p => (Vector3?)p.place)
                .FirstOrDefault();
            return place == null ? new Act(Deed.StandStill, why) : new Act(Deed.Hide, why, from, place);
        }

        /// <summary>A hoarding bug lets nobody take what lies at its nest, a bird its egg.</summary>
        private static bool Guarded(Known known, Thing piece, float now)
        {
            return known.Of(Sort.Monster)
                .Where(m => m.At > now - Wary)
                .Any(m => Vector3.Distance(m.Place, piece.Place) < 5);
        }

        private static Act Lost()
        {
            return new Act(Deed.StandStill, "no way on from here");
        }
    }
}
