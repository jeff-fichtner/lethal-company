using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Live.Tools.Thinking
{
    public enum Sort
    {
        Scrap,
        Monster,
        Trap,
        Door,
        Exit,
        Lift,

        /// <summary>A big powered door. Its name is the code printed on it, which opens it from the ship's terminal.</summary>
        Gate,
    }

    /// <summary>One thing in the facility, as it shows from outside.</summary>
    public sealed class Thing
    {
        public Thing(int id, Sort sort, string name, Vector3 place, float reach)
        {
            Id = id;
            Sort = sort;
            Name = name;
            Place = place;
            Reach = reach;
        }

        public int Id { get; }

        public Sort Sort { get; }

        public string Name { get; }

        /// <summary>Where it stands or lies.</summary>
        public Vector3 Place { get; set; }

        /// <summary>From how far it can be made out in good light.</summary>
        public float Reach { get; }

        /// <summary>What a scan told it is worth, or null.</summary>
        public int? Worth { get; set; }

        public bool TwoHanded { get; set; }

        /// <summary>What it is seen or heard doing: a monster's behaviour, a door standing open.</summary>
        public int Doing { get; set; }

        /// <summary>When it was last noticed.</summary>
        public float At { get; set; }

        /// <summary>Only heard: the place is rough.</summary>
        public bool Heard { get; set; }

        /// <summary>For a turret: whether a place lies in its line of fire.</summary>
        public Func<Vector3, bool>? Covers { get; set; }

        public Thing Copy()
        {
            return (Thing)MemberwiseClone();
        }
    }

    /// <summary>
    /// Everything the player knows of this day's facility. It is filled by looking, scanning and hearing alone, and is
    /// all that the player's decisions are made from.
    /// </summary>
    public sealed class Known
    {
        // Where something should be in plain view and isn't, this often in a row, it is gone.
        private const int Misses = 3;

        // The middle of the view, in degrees.
        private const float PlainView = 60f;

        // A gate's code is printed this high above the floor.
        private const float PlateHeight = 3.6f;

        // From a sound one tells about where it comes from.
        private const float Rough = 3f;

        private readonly Dictionary<int, Thing> _things = new Dictionary<int, Thing>();
        private readonly Dictionary<int, int> _missed = new Dictionary<int, int>();
        private readonly HashSet<int> _givenUp = new HashSet<int>();

        public Known(Func<Vector3, Vector3, bool> open)
        {
            Ground = new KnownGround(open);
        }

        public KnownGround Ground { get; }

        public IEnumerable<Thing> Things => _things.Values;

        public IEnumerable<Thing> Of(Sort sort)
        {
            return _things.Values.Where(t => t.Sort == sort);
        }

        public Thing? Find(int id)
        {
            return _things.TryGetValue(id, out var thing) ? thing : null;
        }

        /// <summary>Takes in what the eyes show of the things there are. The rest stays unknown.</summary>
        /// <param name="clear">Whether nothing stands between two places.</param>
        public List<Thing> Look(Sight sight, IEnumerable<Thing> there, float now, Func<Vector3, bool> lit, Func<Vector3, Vector3, bool> clear)
        {
            return Look(sight, there, now, lit, (_, from, to) => clear(from, to));
        }

        /// <summary>Takes in what the eyes show of the things there are. The rest stays unknown.</summary>
        /// <param name="clear">Whether nothing but the thing itself stands between two places.</param>
        /// <returns>What is noticed for the first time.</returns>
        public List<Thing> Look(Sight sight, IEnumerable<Thing> there, float now, Func<Vector3, bool> lit, Func<Thing, Vector3, Vector3, bool> clear)
        {
            var fresh = new List<Thing>();
            var shown = new HashSet<int>();
            foreach (var thing in there)
            {
                if (!sight.Shows(thing.Place, thing.Reach, lit, (from, to) => clear(thing, from, to)))
                {
                    continue;
                }
                shown.Add(thing.Id);
                if (Take(thing, now, heard: false))
                {
                    fresh.Add(_things[thing.Id]);
                }
            }
            var middle = new Sight(sight.Eye, sight.Ahead, PlainView);
            foreach (var gone in _things.Values.Where(t => !shown.Contains(t.Id)).ToList())
            {
                if (!middle.Shows(gone.Place, gone.Reach * 0.6f, lit, (from, to) => clear(gone, from, to)))
                {
                    continue;
                }
                _missed.TryGetValue(gone.Id, out var times);
                _missed[gone.Id] = times + 1;
                if (times + 1 >= Misses)
                {
                    Forget(gone.Id);
                }
            }
            return fresh;
        }

        /// <summary>Takes in a sound: what makes it, and about where. What it is doing shows to the eye only, the Jester's music aside.</summary>
        public bool Hear(Thing source, float loud, Vector3 ear, float now)
        {
            var known = Find(source.Id);
            if (Vector3.Distance(source.Place, ear) > loud || (known != null && !known.Heard && known.At > now - 1))
            {
                return false;
            }
            var rough = source.Copy();
            rough.Place = new Vector3(MathF.Round(source.Place.X / Rough) * Rough, source.Place.Y, MathF.Round(source.Place.Z / Rough) * Rough);
            if (source.Name != "Jester")
            {
                rough.Doing = known?.Doing ?? 0;
            }
            return Take(rough, now, heard: true);
        }

        /// <summary>What the scan writes beside a piece on the screen.</summary>
        public void Scanned(int id, int worth)
        {
            if (_things.TryGetValue(id, out var thing) && worth > 0)
            {
                thing.Worth = worth;
            }
        }

        /// <summary>The code of a gate was typed, or the building's power is off, which opens them all: what lies behind it is new.</summary>
        public void Opened(Thing gate)
        {
            gate.Doing = 1;
            Ground.Reopen(gate.Place - (Vector3.UnitY * PlateHeight));
        }

        /// <summary>The scan marks a thing on the screen, in the dark too.</summary>
        public void Marked(Thing thing, float now)
        {
            Take(thing, now, heard: false);
        }

        public void Forget(int id)
        {
            _things.Remove(id);
            _missed.Remove(id);
        }

        /// <summary>Tried without success: left alone from now on.</summary>
        public void GiveUp(int id)
        {
            _givenUp.Add(id);
        }

        public bool GivenUp(int id)
        {
            return _givenUp.Contains(id);
        }

        private bool Take(Thing thing, float now, bool heard)
        {
            _things.TryGetValue(thing.Id, out var before);
            var copy = thing.Copy();
            copy.Worth = before?.Worth;
            copy.At = now;
            copy.Heard = heard;
            _things[thing.Id] = copy;
            _missed.Remove(thing.Id);
            return before == null;
        }
    }
}
