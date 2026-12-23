#nullable enable
using System.Collections.Generic;
using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>How the player was moving.</summary>
    public enum Gait
    {
        Walk,
        Run,
        Crouch,
        Jump,
        Fall,
        Ladder,
    }

    /// <summary>One moment of a player's way.</summary>
    public readonly struct Moment
    {
        public Moment(float time, string area, Vector3 at, Gait gait, string? room = null, int roomNumber = -1, Vector3 spot = default)
        {
            Time = time;
            Area = area;
            At = at;
            Gait = gait;
            Room = room;
            RoomNumber = roomNumber;
            Spot = spot;
        }

        public float Time { get; }

        /// <summary>The part of the moon: in the ship, outside, or inside the building.</summary>
        public string Area { get; }

        public Vector3 At { get; }

        public Gait Gait { get; }

        /// <summary>Inside: the kind of room, the same on every day.</summary>
        public string? Room { get; }

        /// <summary>Inside: which room of today's maze it is.</summary>
        public int RoomNumber { get; }

        /// <summary>Inside: the place seen from the room itself, so that it holds for every copy of that kind of room.</summary>
        public Vector3 Spot { get; }
    }

    /// <summary>The way walked through one area, from where it was entered to where it was left.</summary>
    public sealed class Leg
    {
        public Leg(string area, string from)
        {
            Area = area;
            From = from;
        }

        public string Area { get; }

        public string From { get; }

        /// <summary>Where it led, or null while it goes on.</summary>
        public string? To { get; internal set; }

        public List<Moment> Moments { get; } = new List<Moment>();
    }

    /// <summary>Turns a player's moments into legs, keeping the ones that tell something: a step further, or another gait.</summary>
    public sealed class Recording
    {
        public const string Ship = "ship";

        private const float Step = 0.4f;

        private readonly List<Leg> _legs = new List<Leg>();
        private Moment? _last;

        public IReadOnlyList<Leg> Legs => _legs;

        /// <summary>Takes the next moment in. <paramref name="door"/> names the door nearest to the player; it is asked only when the area changes. True when a leg ended.</summary>
        public bool Add(Moment now, System.Func<string> door)
        {
            var before = _last;
            _last = now;
            if (before == null)
            {
                if (now.Area != Ship)
                {
                    Begin(now, "here");
                }
                return false;
            }
            var leg = Open();
            if (before.Value.Area != now.Area)
            {
                var through = before.Value.Area == Ship || now.Area == Ship ? Ship : door();
                if (leg != null)
                {
                    leg.To = through;
                }
                if (now.Area != Ship)
                {
                    Begin(now, through);
                }
                return leg != null;
            }
            if (leg != null)
            {
                var kept = leg.Moments[leg.Moments.Count - 1];
                if (kept.Gait != now.Gait || Vector3.Distance(kept.At, now.At) >= Step)
                {
                    leg.Moments.Add(now);
                }
            }
            return false;
        }

        /// <summary>Ends the leg under way, such as when the player died. True when there was one.</summary>
        public bool End(string why)
        {
            var leg = Open();
            _last = null;
            if (leg == null)
            {
                return false;
            }
            leg.To = why;
            return true;
        }

        private Leg? Open()
        {
            return _legs.Count > 0 && _legs[_legs.Count - 1].To == null ? _legs[_legs.Count - 1] : null;
        }

        private void Begin(Moment now, string from)
        {
            var leg = new Leg(now.Area, from);
            leg.Moments.Add(now);
            _legs.Add(leg);
        }
    }
}
