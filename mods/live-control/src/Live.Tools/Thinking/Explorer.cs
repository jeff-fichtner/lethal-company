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

        /// <summary>What the scrap in the hands is worth.</summary>
        public int Load { get; set; }

        /// <summary>The day, 0 to 1: read off the clock, or counted on since it was last in view.</summary>
        public float DayPart { get; set; }

        /// <summary>How much of a day one walked metre takes.</summary>
        public float DayPerMetre { get; set; } = 1f / 3000;

        /// <summary>The walk between this building's door and the ship, in metres.</summary>
        public float DoorToShip { get; set; } = 120;

        /// <summary>A gate's code, typed at the ship's terminal, still opens it: not once the building's power is off.</summary>
        public bool TypesCodes { get; set; } = true;

        /// <summary>When the player means to be aboard.</summary>
        public float Aboard { get; set; } = 0.54f;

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

        /// <summary>How far the errand is, in metres on foot.</summary>
        public float Metres { get; set; } = 30;

        /// <summary>What drives one out is slow and goes elsewhere once nobody is there: worth a wait at the door.</summary>
        public bool Passes { get; set; }

        /// <summary>Through the danger, as nothing else is left.</summary>
        public bool Forced { get; set; }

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
        public const int Hurt = 45;

        // Heavier than this, it goes home.
        private const float Laden = 1.75f;

        // With a piece for both hands, a load worth this much is worth the way home.
        public const int GoodLoad = 60;

        // Scrap worth this much is brought aboard before looking further: a death loses it, and the way there and back
        // takes a third of the day.
        private const int FullLoad = 110;

        // Metres worth walking for one more small piece with a good load in the hands.
        private const float Handy = 20;

        // What a piece nobody scanned is likely worth.
        private const int Unscanned = 35;

        // Danger on a way, counted as metres, from which on it isn't taken.
        private const float Deadly = 100;

        // Later than this in the day, waiting is as deadly.
        private const float LastChance = 0.8f;

        // A slow one is still about where it was, long after it was last noticed.
        private const float SlowWary = 120f;

        // Its pace as a part of the player's.
        private const float SlowPace = 0.15f;

        // When the way home comes this near to something slow, it is time to take it: its berth, and what it creeps while one decides.
        private const float Closing = 10.5f;


        // As near as something slow is let come in a corner without another way out.
        private const float Cornered = 6f;

        // Places tried for luring it out of the way.
        private const int Lures = 14;

        // With no more free slots than this, the next big piece sends one home.
        private const int Worthwhile = 2;

        // Metres left over that are too few to go on exploring before a big piece is fetched.
        private const float Spare = 70;

        // Behind cover to the shoulders.
        private static readonly Vector3[] Sides = { Vector3.UnitX * 0.5f, -Vector3.UnitX * 0.5f, Vector3.UnitZ * 0.5f, -Vector3.UnitZ * 0.5f };

        // This near to the way walked, one has seen what there is.
        private const float Passed = 7;

        // Doors and stairs lead on like an opening this wide.
        private const float Wide = 10;

        // Metres to walk behind a gate that are worth the way for its code.
        private const float Behind = 150;

        // As high as a piece may lie above the floor to be in reach.
        private const float Shelf = 2.6f;

        // An opening the eye goes this deep into is a passage, however narrow and near the way walked.
        private const float Deep = 5;

        // The middle of a door is this high above its foot.
        private const float DoorMiddle = 1.6f;

        // Metres worth walking past an opening of one place for a wide one.
        private const float Corner = 150f;

        /// <summary>The danger to deal with now, or null when the errand can go on.</summary>
        public static Act? Alarm(Known known, Self self)
        {
            var aimed = known.Of(Sort.Trap).FirstOrDefault(t => t.Doing > 0 && t.At > self.Now - 1.5f && t.Covers != null && t.Covers(self.Place));
            if (aimed != null)
            {
                return OutOfFire(known, self, aimed);
            }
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
            var inside = ((self.Aboard - self.DayPart) / self.DayPerMetre) - (self.DoorToShip * self.Weight);
            var left = inside - ((home ?? 60) * self.Weight);
            if (left <= 0)
            {
                return Out(known, self, "it is time to go back") ?? Look(known, self, ground) ?? Lost();
            }
            if (self.Health < Hurt)
            {
                return Out(known, self, $"only {self.Health} health") ?? Look(known, self, ground) ?? Lost();
            }
            if (self.FreeSlots == 0 || self.BothHands || self.Weight > Laden)
            {
                return Out(known, self, "it can't carry more") ?? Look(known, self, ground) ?? Lost();
            }
            var slow = FromSlow(known, self, ground);
            if (slow != null)
            {
                return slow;
            }
            var back = Backs(known, self);
            var nearest = known.Of(Sort.Exit).Where(e => ground.To(e.Place) != null).OrderBy(e => ground.To(e.Place)).FirstOrDefault();
            var fromExit = nearest == null ? null : known.Ground.From(nearest.Place, self.BothHands, dangers);
            var opening = Look(known, self, ground, InTime, back);
            var pieces = known.Of(Sort.Scrap)
                .Where(s => !known.GivenUp(s.Id) && !Guarded(known, s, self.Now))
                .Select(s => (thing: s, foot: Foot(ground, s.Place)))
                .Where(s => !UnderFire(known, s.foot) && back(s.foot))
                .Select(s => (s.thing, s.foot, metres: ground.To(s.foot)))
                .Where(s => InTime(s.foot, s.metres) && !Barred(ground, s.foot))
                .Select(s => (s.thing, metres: s.metres ?? 0, score: (s.metres ?? 0) / MathF.Sqrt(Worth(s.thing))))
                .OrderBy(s => s.score)
                .ToList();
            var laden = self.Load >= FullLoad;
            var small = pieces.Where(s => !s.thing.TwoHanded && (!laden || s.metres < Handy)).Select(s => s.thing).FirstOrDefault();
            if (small != null)
            {
                return new Act(Deed.Take, small.Worth == null ? "not scanned" : $"worth {small.Worth}", small);
            }
            // A piece for both hands ends the round, so it comes last: once the load is worth the way, the time is short, or nothing else is left.
            var (big, far, _) = pieces.FirstOrDefault(s => !laden || s.metres < Handy);
            if (big != null && (laden || opening == null || self.Load + Worth(big) >= GoodLoad || self.FreeSlots <= Worthwhile || (left / 2) - far < Spare))
            {
                return new Act(Deed.Take, $"worth {Worth(big)}, the last piece of the round", big);
            }
            if (laden && Out(known, self, $"a load worth {self.Load} goes aboard first") is Act aboard)
            {
                return aboard;
            }
            // Behind a shut gate lies more than in the nooks on this side, as long as the day has room for the way to the ship and back.
            var shut = known.Of(Sort.Gate).FirstOrDefault(g => g.Doing == 0);
            if (shut != null && self.TypesCodes && (opening == null || (opening.Deed == Deed.Explore && !Passage(known, opening.Place!.Value)))
                && inside - ((home ?? 60) * 2) - (self.DoorToShip * 2) > Behind
                && Out(known, self, $"gate {shut.Name} is shut: its code is typed aboard") is Act away)
            {
                return away;
            }
            if (opening != null)
            {
                return opening;
            }
            return Out(known, self, "nothing more to find") ?? Lost();

            // Whether one gets there and from there home in the time left.
            bool InTime(Vector3 place, float? metres)
            {
                return metres != null && metres + ((fromExit?.Walk(place) ?? (metres + (home ?? 60))) * self.Weight) < inside;
            }
        }

        /// <summary>The ground below a piece: on a shelf or a machine it lies higher than the ground one stands on.</summary>
        private static Vector3 Foot(KnownGround.Distances ground, Vector3 piece)
        {
            for (var down = 0f; down <= Shelf; down += 0.8f)
            {
                var foot = piece - (Vector3.UnitY * down);
                if (ground.To(foot) != null)
                {
                    return foot;
                }
            }
            return piece;
        }

        private static int Worth(Thing piece)
        {
            return piece.Worth ?? Nature.Price(piece.Name) ?? Unscanned;
        }

        /// <summary>Why an errand to a place is off: something slow is about to stand in the way there or home.</summary>
        public static string? Cut(Known known, Self self, Vector3 goal)
        {
            if (!Slow(known, self.Now).Any())
            {
                return null;
            }
            var ground = known.Ground.From(self.Place, self.BothHands, Dangers(known, self.Now));
            return Barred(ground, goal) ? "the way there is cut off" : FromSlow(known, self, ground)?.Why;
        }

        /// <summary>Whether every way to a place leads close by something slow.</summary>
        public static bool Blocked(Known known, Self self, Vector3 goal)
        {
            return Slow(known, self.Now).Any() && Barred(known.Ground.From(self.Place, self.BothHands, Dangers(known, self.Now)), goal);
        }

        private static IEnumerable<Thing> Slow(Known known, float now)
        {
            return known.Of(Sort.Monster).Where(m => m.At > now - SlowWary && Nature.Of(m.Name, m.Doing).answer == Response.StepAway);
        }

        /// <summary>
        /// Something slow is never to come between the player and the way out: before that one goes home, and after it one
        /// draws it to where one gets around it.
        /// </summary>
        private static Act? FromSlow(Known known, Self self, KnownGround.Distances ground)
        {
            var slow = Slow(known, self.Now).OrderBy(m => Vector3.Distance(m.Place, self.Place)).ToList();
            var exit = slow.Count == 0 ? null : known.Of(Sort.Exit).Where(e => ground.To(e.Place) != null).OrderBy(e => ground.To(e.Place)).FirstOrDefault();
            if (exit == null)
            {
                return null;
            }
            if (Barred(ground, exit.Place))
            {
                return Draw(known, self, ground, slow[0], exit);
            }
            var dangers = Dangers(known, self.Now);
            foreach (var one in slow)
            {
                var clear = known.Ground.Clearance(self.Place, exit.Place, self.BothHands, dangers, one.Place, SlowPace, Closing);
                if (clear < Closing)
                {
                    return new Act(Deed.GoOut, $"{one.Name} comes within {clear:0} m of the way out", exit) { Passes = true };
                }
            }
            return null;
        }

        /// <summary>It always comes straight after the player: waits where that leaves the way out free.</summary>
        private static Act Draw(Known known, Self self, KnownGround.Distances ground, Thing slow, Thing exit)
        {
            var why = $"{slow.Name} in the way out, {Vector3.Distance(slow.Place, self.Place):0} m away";
            if (self.DayPart > LastChance)
            {
                return new Act(Deed.GoOut, $"{why}, and no time left", exit) { Forced = true };
            }
            var berth = Nature.Of(slow.Name, slow.Doing).berth;
            var others = Dangers(known, self.Now).Where(d => Vector3.Distance(d.Center, slow.Place) > 0.5f).ToList();
            var places = ground.All().Where(p => p.metres < 90).OrderBy(p => p.metres).ToList();
            foreach (var (place, _) in places.Where((_, i) => i % Math.Max(1, places.Count / Lures) == 0))
            {
                var course = known.Ground.Way(slow.Place, place, false, others);
                if (course == null || Way.Length(course) < berth + 1)
                {
                    continue;
                }
                var there = others.Append(new Danger(slow.Name, Before(course, berth + 0.5f), berth, 60, walks: true)).ToList();
                if (!Barred(known.Ground.From(place, self.BothHands, there), exit.Place))
                {
                    return new Act(Deed.Hide, $"{why}, draws it here", slow, place);
                }
            }
            var near = known.Ground.Between(slow.Place, self.Place, berth + 1);
            return near < Cornered && self.Health > 70
                ? new Act(Deed.GoOut, $"{why}, cornered", exit) { Forced = true }
                : Hide(known, self, slow, why);
        }

        /// <summary>The place some metres before the end of a way.</summary>
        private static Vector3 Before(IReadOnlyList<Vector3> way, float metres)
        {
            for (var i = way.Count - 1; i > 0; i--)
            {
                var far = Vector3.Distance(way[i], way[i - 1]);
                if (far >= metres)
                {
                    return Vector3.Lerp(way[i], way[i - 1], metres / far);
                }
                metres -= far;
            }
            return way[0];
        }

        /// <summary>Whether one still gets home from a place once something slow has come some metres on.</summary>
        private static Func<Vector3, bool> Backs(Known known, Self self)
        {
            var slow = Slow(known, self.Now).ToList();
            var exit = slow.Count == 0 ? null : known.Of(Sort.Exit).OrderBy(e => Vector3.Distance(e.Place, self.Place)).FirstOrDefault();
            if (exit == null)
            {
                return _ => true;
            }
            var swollen = Dangers(known, self.Now)
                .Select(d => slow.Any(s => Vector3.Distance(s.Place, d.Center) < 0.1f) ? new Danger(d.Name, d.Center, d.Radius + 4, d.Weight, walks: true) : d)
                .ToList();
            var home = known.Ground.From(exit.Place, self.BothHands, swollen);
            return place => !Barred(home, place);
        }

        private static Act OutOfFire(Known known, Self self, Thing turret)
        {
            var cover = known.Ground.From(self.Place, self.BothHands, new List<Danger>()).All()
                .Where(p => !turret.Covers!(p.place))
                // Full cover a few steps on beats an edge, but a near edge beats a long run through the fire.
                .OrderBy(p => p.metres + (Sides.All(s => !turret.Covers!(p.place + s)) ? 0 : 2.5f))
                .Select(p => (Vector3?)p.place)
                .FirstOrDefault() ?? self.Place;
            return new Act(Deed.Hide, $"a turret aims, cover {Vector3.Distance(cover, self.Place):0} m away", turret, cover);
        }

        public static List<Danger> Dangers(Known known, float now)
        {
            return known.Things
                .Where(t => t.Sort == Sort.Trap || t.At > now - Wary || (t.At > now - SlowWary && Nature.Of(t.Name, t.Doing).answer == Response.StepAway))
                .Select(t => (thing: t, danger: Nature.Danger(t)))
                .Where(d => d.danger != null)
                .Select(d => Nature.Of(d.thing.Name, d.thing.Doing).answer == Response.StepAway && d.thing.Sort == Sort.Monster
                    // It creeps on while nobody looks.
                    ? new Danger(d.danger!.Value.Name, d.danger.Value.Center, d.danger.Value.Radius + Math.Min(6, (now - d.thing.At) * 0.35f), d.danger.Value.Weight, walks: true)
                    : d.danger!.Value)
                .ToList();
        }

        private static Act? Look(Known known, Self self, KnownGround.Distances ground, Func<Vector3, float?, bool>? inTime = null, Func<Vector3, bool>? back = null)
        {
            var openings = known.Ground.Openings()
                .Select(o => (o.place, o.size, leads: o.stairs || known.Ground.Depth(o.place) > Deep))
                .Select(o => (o.place, metres: ground.To(o.place), size: o.leads ? MathF.Max(o.size, Wide) : o.size, door: (Thing?)null, o.leads))
                .Concat(known.Of(Sort.Door)
                    .Where(d => d.Doing == 0 && !known.GivenUp(d.Id))
                    .Select(d => (thing: d, foot: d.Place - (Vector3.UnitY * DoorMiddle)))
                    .Select(d => (place: d.foot, metres: ground.To(d.foot), size: Wide, door: (Thing?)d.thing, leads: true)))
                .Concat(known.Of(Sort.Lift)
                    .Where(l => !known.GivenUp(l.Id))
                    .Select(l => (place: l.Place, metres: ground.To(l.Place), size: 1f, door: (Thing?)l, leads: true)))
                .Where(o => o.metres != null && (inTime == null || inTime(o.place, o.metres)) && !Barred(ground, o.place) && !UnderFire(known, o.place) && (back == null || back(o.place)))
                // Wide openings lead on, small ones are mostly corners of a room already seen; the nearest first keeps the way short.
                // Another floor comes once this one is done.
                .OrderBy(o => o.door?.Sort == Sort.Lift)
                .ThenBy(o => o.metres + (Corner / o.size) + (o.leads ? 0 : Leftover(known.Ground.FromTrail(o.place))))
                .ToList();
            if (openings.Count == 0)
            {
                return null;
            }
            var (place, metres, _, door, _) = openings[0];
            if (door != null)
            {
                return new Act(door.Sort == Sort.Lift ? Deed.Ride : Deed.OpenDoor, $"{metres:0} m away", door, place) { Metres = metres ?? 30 };
            }
            return new Act(Deed.Explore, $"{metres:0} m away, {openings.Count} openings left", null, place) { Metres = metres ?? 30 };
        }

        private static bool Passage(Known known, Vector3 opening)
        {
            return known.Ground.Depth(opening) > Deep || known.Ground.Openings().Any(o => o.place == opening && (o.stairs || o.size >= Wide));
        }

        /// <summary>What is still unseen beside the way walked is a nook, passed by already: rooms not yet come near go first.</summary>
        private static float Leftover(float fromTrail)
        {
            return MathF.Max(0, Passed - fromTrail) * 10;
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
            if (exit != null && Barred(ground, exit.Place) && Slow(known, self.Now).OrderBy(m => Vector3.Distance(m.Place, self.Place)).FirstOrDefault() is Thing bar)
            {
                return Draw(known, self, ground, bar, exit);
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

        /// <summary>Nobody goes to a place in a turret's line of fire from which cover is out of reach.</summary>
        private static bool UnderFire(Known known, Vector3 place)
        {
            return known.Of(Sort.Trap).Any(t => t.Covers != null && known.Ground.DeepInFire(place, t.Covers));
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
