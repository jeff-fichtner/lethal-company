using System.Collections.Generic;
using LethalBots.AI;
using UnityEngine;
using UnityEngine.AI;

namespace Route.Planner
{
    /// <summary>Walking distances over the map the bots walk on, remembered for places that stay put.</summary>
    internal sealed class Distances
    {
        /// <summary>What the mineshaft's elevator costs, as metres of walking: calling it, the ride and its doors.</summary>
        public const float ElevatorRide = 90f;

        private const float Reach = 4f;

        private readonly Dictionary<(Vector3, Vector3), float> _known = new Dictionary<(Vector3, Vector3), float>();
        private readonly NavMeshPath _path = new NavMeshPath();

        public void Forget()
        {
            _known.Clear();
        }

        public float Known(LethalBotAI bot, Vector3 from, Vector3 to)
        {
            if (!_known.TryGetValue((from, to), out var metres))
            {
                metres = Measure(bot, from, to);
                _known[(from, to)] = metres;
            }
            return metres;
        }

        /// <summary>The way down by the elevator where no stairs lead.</summary>
        public float Down(LethalBotAI bot, Vector3 from, Vector3 to)
        {
            var elevator = LethalBotAI.ElevatorScript;
            var metres = Known(bot, from, to);
            return elevator == null || !float.IsInfinity(metres)
                ? metres
                : Known(bot, from, elevator.elevatorTopPoint.position) + ElevatorRide + Known(bot, elevator.elevatorBottomPoint.position, to);
        }

        public float Up(LethalBotAI bot, Vector3 from, Vector3 to)
        {
            var elevator = LethalBotAI.ElevatorScript;
            var metres = Known(bot, from, to);
            return elevator == null || !float.IsInfinity(metres)
                ? metres
                : Known(bot, from, elevator.elevatorBottomPoint.position) + ElevatorRide + Known(bot, elevator.elevatorTopPoint.position, to);
        }

        /// <summary>Metres from one place to another out of every turret's sight, or infinity when no such way leads there.</summary>
        public float Measure(LethalBotAI bot, Vector3 from, Vector3 to)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = bot.agent.agentTypeID, areaMask = bot.agent.areaMask };
            var safely = new NavMeshQueryFilter { agentTypeID = bot.agent.agentTypeID, areaMask = bot.agent.areaMask & ~TurretSight.Mask };
            if (!NavMesh.SamplePosition(from, out var start, Reach, filter)
                || !NavMesh.SamplePosition(to, out var end, Reach, filter)
                || ((start.mask | end.mask) & TurretSight.Mask) != 0
                || !NavMesh.CalculatePath(start.position, end.position, safely, _path)
                || _path.status != NavMeshPathStatus.PathComplete)
            {
                return float.PositiveInfinity;
            }
            var corners = _path.corners;
            var metres = 0f;
            for (var i = 1; i < corners.Length; i++)
            {
                metres += Vector3.Distance(corners[i - 1], corners[i]);
            }
            return metres;
        }
    }
}
