using System.Collections.Generic;
using System.Linq;
using Live.Tools;
using Route.Guide.Thinking;
using UnityEngine;
using UnityEngine.AI;
using Numbers = System.Numerics.Vector3;

namespace Route.Guide
{
    /// <summary>The game's walkable map, as far as a person can use it.</summary>
    internal sealed class Ground : IGround
    {
        // A short reach first: a wide one can take the floor below for the one stood on.
        private static readonly float[] Reaches = { 0.4f, 1f, 4f };

        public IReadOnlyList<Numbers>? Way(Numbers from, Numbers to, bool bothHands)
        {
            return Floor(from) is Vector3 start && Floor(to) is Vector3 end
                ? WalkableMap.Way(start, end, bothHands)?.Select(Eyes.Of).ToArray()
                : null;
        }

        private static Vector3? Floor(Numbers near)
        {
            foreach (var reach in Reaches)
            {
                if (NavMesh.SamplePosition(Eyes.Of(near), out var hit, reach, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }
            return null;
        }
    }
}
