using System.Collections.Generic;
using System.Linq;
using Route.Guide.Thinking;
using UnityEngine;
using UnityEngine.AI;
using Numbers = System.Numerics.Vector3;

namespace Route.Guide
{
    /// <summary>The game's walkable map, as its own monsters and the ship's radar use it.</summary>
    internal sealed class Ground : IGround
    {
        // A short reach first: a wide one can take the floor below for the one stood on.
        private static readonly float[] Reaches = { 0.4f, 1f, 4f };

        private readonly NavMeshPath _path = new NavMeshPath();

        public IReadOnlyList<Numbers>? Way(Numbers from, Numbers to)
        {
            if (!(Floor(from) is Vector3 start)
                || !(Floor(to) is Vector3 end)
                || !NavMesh.CalculatePath(start, end, NavMesh.AllAreas, _path)
                || _path.status != NavMeshPathStatus.PathComplete)
            {
                return null;
            }
            return _path.corners.Select(Eyes.Of).ToArray();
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
