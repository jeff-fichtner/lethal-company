using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>
    /// How the feet get on, over one walk after the other: the seconds they gained no ground. A walk that is called off
    /// and begun anew in the same place goes on where the last one stood.
    /// </summary>
    public sealed class Footing
    {
        // Less than this gained in a second is no getting on.
        private const float Gain = 0.5f;

        // A walk begun this soon and this near is the same trouble going on.
        private const float Soon = 3f;
        private const float Near = 1f;

        private Vector3 _place;
        private float _checked = float.NegativeInfinity;
        private float _walked = float.NegativeInfinity;

        /// <summary>The seconds without getting on, less those since with it.</summary>
        public int Stuck { get; private set; }

        /// <summary>A walk begins.</summary>
        public void Begin(Vector3 place, float now)
        {
            if (now > _walked + Soon || Vector3.Distance(place, _place) > Near)
            {
                Stuck = 0;
                Again(place, now);
            }
            _walked = now;
        }

        /// <summary>Once a frame while walking: true when another second went by without getting on.</summary>
        public bool Fails(Vector3 place, float now)
        {
            _walked = now;
            if (now <= _checked + 1f)
            {
                return false;
            }
            var fails = Vector3.Distance(place, _place) < Gain;
            Stuck = fails ? Stuck + 1 : System.Math.Max(0, Stuck - 1);
            Again(place, now);
            return fails;
        }

        /// <summary>Something else than walking was done: the second begins anew.</summary>
        public void Again(Vector3 place, float now)
        {
            _place = place;
            _checked = now;
            _walked = now;
        }

        /// <summary>One more reason to try something else, noticed before the second was over.</summary>
        public void Trouble()
        {
            Stuck++;
        }

        /// <summary>The walk was given up as stuck: the next one begins with everything still to try.</summary>
        public void GiveUp()
        {
            Stuck = 0;
        }
    }

    /// <summary>
    /// Notices from the player's own place that a day stands still, whatever holds it up: how often it was stuck near one
    /// place, for something else to be tried each time.
    /// </summary>
    public sealed class Standstill
    {
        // Within this, one is still in the same place.
        private const float Place = 3f;

        private readonly float _patience;
        private readonly System.Collections.Generic.List<Vector3> _stuck = new System.Collections.Generic.List<Vector3>();
        private Vector3 _place;
        private float? _since;

        /// <param name="patience">As many seconds in one place are too many.</param>
        public Standstill(float patience)
        {
            _patience = patience;
        }

        /// <summary>There is a good reason to wait here, or something was got done.</summary>
        public void Rest()
        {
            _since = null;
        }

        /// <summary>Told again and again where the player is: how often it has stood still about here, once it does so anew; 0 otherwise.</summary>
        public int Times(Vector3 place, float now)
        {
            if (_since == null || Vector3.Distance(place, _place) > Place)
            {
                _place = place;
                _since = now;
                return 0;
            }
            return now > _since + _patience ? Stuck(place) : 0;
        }

        /// <summary>A walk gave up here: how often that has happened about here.</summary>
        public int Stuck(Vector3 place)
        {
            _since = null;
            _stuck.Add(place);
            var times = 0;
            foreach (var before in _stuck)
            {
                times += Vector3.Distance(before, place) < Place ? 1 : 0;
            }
            return times;
        }
    }
}
