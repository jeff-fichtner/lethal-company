using System;
using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>What the player's eyes take in from where they are: only what is ahead, near enough for the light, and not covered.</summary>
    public readonly struct Sight
    {
        /// <summary>As far as one makes things out in the dark, in metres: the game lights the ten around the player faintly.</summary>
        public const float InTheDark = 9f;

        private readonly float _cosine;

        /// <param name="across">The whole angle the picture spans, in degrees.</param>
        public Sight(Vector3 eye, Vector3 ahead, float across)
        {
            Eye = eye;
            Ahead = Vector3.Normalize(ahead);
            _cosine = MathF.Cos(across / 2 * MathF.PI / 180);
        }

        public Vector3 Eye { get; }

        public Vector3 Ahead { get; }

        /// <param name="reach">As far as a thing of this size shows in good light.</param>
        /// <param name="lit">Whether light falls on a place.</param>
        /// <param name="clear">Whether nothing stands between two places.</param>
        public bool Shows(Vector3 place, float reach, Func<Vector3, bool> lit, Func<Vector3, Vector3, bool> clear)
        {
            var way = place - Eye;
            var far = way.Length();
            if (far > reach)
            {
                return false;
            }
            if (far > 0.3f && Vector3.Dot(way / far, Ahead) < _cosine)
            {
                return false;
            }
            return (far <= InTheDark || lit(place)) && clear(Eye, place);
        }
    }
}
