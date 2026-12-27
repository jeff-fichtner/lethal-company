using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Live.Tools.Fair
{
    /// <summary>The mine's elevator, as one standing before it or in it sees it.</summary>
    internal sealed class Lift
    {
        private readonly MineshaftElevatorController _lift;

        public Lift(MineshaftElevatorController lift)
        {
            _lift = lift;
        }

        /// <summary>Where one stands in the cabin.</summary>
        public Vector3 Cabin => _lift.elevatorInsidePoint.position;

        public bool Moves => !_lift.elevatorFinishedMoving;

        public bool Here => !Moves && Mathf.Abs(Cabin.y - Live.Tools.Here.Feet.y) < 2.5f;

        public bool Down => _lift.elevatorMovingDown;

        /// <summary>The landing of the floor one is on.</summary>
        public Vector3 Landing
        {
            get
            {
                var feet = Live.Tools.Here.Feet;
                var top = _lift.elevatorTopPoint.position;
                var bottom = _lift.elevatorBottomPoint.position;
                return Mathf.Abs(top.y - feet.y) < Mathf.Abs(bottom.y - feet.y) ? top : bottom;
            }
        }

        /// <summary>The button in the cabin.</summary>
        public InteractTrigger? Button => Nearest(nameof(MineshaftElevatorController.PressElevatorButton));

        /// <summary>The button beside the shaft that calls the cabin.</summary>
        public InteractTrigger? Call => Nearest(nameof(MineshaftElevatorController.CallElevator));

        private static InteractTrigger? Nearest(string does)
        {
            return Object.FindObjectsByType<InteractTrigger>(FindObjectsSortMode.None)
                .Where(t => Vector3.Distance(t.transform.position, Live.Tools.Here.Feet) < 12)
                .Where(t => Enumerable.Range(0, t.onInteract.GetPersistentEventCount()).Any(i => t.onInteract.GetPersistentMethodName(i) == does))
                .OrderBy(t => Vector3.Distance(t.transform.position, Live.Tools.Here.Feet))
                .FirstOrDefault();
        }
    }
}
