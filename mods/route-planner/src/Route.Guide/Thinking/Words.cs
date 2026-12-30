using System;
using System.Collections.Generic;
using System.Linq;

namespace Route.Guide.Thinking
{
    /// <summary>What the panel says: the one thing to do now, what comes after it, and why.</summary>
    public sealed class Words
    {
        private Words(string now, string next, string why)
        {
            Now = now;
            Next = next;
            Why = why;
        }

        public string Now { get; }

        public string Next { get; }

        public string Why { get; }

        /// <param name="toQuota">What the quota still lacks when everything aboard is sold at the full price; 0 or less when it is met.</param>
        public static Words For(Course course, Scene scene, string backBy, int toQuota)
        {
            if (course.Legs.Count == 0)
            {
                return new Words(
                    "Stay aboard: the day is done",
                    scene.Things.Count == 0 ? "No scrap is left in the facility" : $"Nothing more fits before {backBy}",
                    Quota(toQuota));
            }
            var legs = course.Legs;
            var after = legs.Skip(1).Where(l => l.To != Stop.Lift).Select(Then).ToList();
            var next = after.Count == 0 ? $"Then: {(course.Errand.Value > 0 ? "set out again" : "stay aboard")}" : $"Then: {string.Join(", ", after)}";
            return new Words($"{Do(legs[0])}, {legs[0].Walk.Metres:0} m", next, $"{Quota(toQuota)}. {Spare(course, scene, backBy)}");
        }

        public static string NameOf(DoorPair door)
        {
            return door.Number == 0 ? "the main entrance" : $"fire exit {door.Number}";
        }

        private static string Do(Leg leg)
        {
            switch (leg.To)
            {
                case Stop.Scrap: return $"Get the {Named(leg.Thing!)}";
                case Stop.WayIn: return $"Go in by {NameOf(leg.Door!)}";
                case Stop.WayOut: return $"Go out by {NameOf(leg.Door!)}";
                case Stop.Lift: return "Take the elevator";
                case Stop.Ship: return "Go back to the ship";
                default: throw new ArgumentOutOfRangeException(nameof(leg), leg.To, "A stop without words");
            }
        }

        private static string Then(Leg leg)
        {
            switch (leg.To)
            {
                case Stop.Scrap: return Named(leg.Thing!);
                case Stop.WayIn: return $"in by {NameOf(leg.Door!)}";
                case Stop.WayOut: return $"out by {NameOf(leg.Door!)}";
                case Stop.Ship: return "the ship";
                default: throw new ArgumentOutOfRangeException(nameof(leg), leg.To, "A stop without words");
            }
        }

        private static string Named(Thing thing)
        {
            return $"{thing.Piece.Name} ({thing.Piece.Value})";
        }

        private static string Quota(int lacking)
        {
            return lacking > 0 ? $"The quota lacks {lacking}" : "The quota is covered";
        }

        private static string Spare(Course course, Scene scene, string backBy)
        {
            var spare = (int)(scene.SecondsLeft - course.Seconds);
            var time = $"{Math.Abs(spare) / 60}:{Math.Abs(spare) % 60:00}";
            return spare >= 0 ? $"Aboard {time} before {backBy}" : $"Aboard {time} after {backBy}: hurry";
        }
    }
}
