using System.Collections.Generic;
using System.Linq;
using GameNetcodeStuff;
using Live.Protocol;
using UnityEngine;

namespace Live.Tools
{
    /// <summary>The running game's main objects, with a plain error when one isn't there yet.</summary>
    internal static class Here
    {
        public static StartOfRound Round => StartOfRound.Instance != null
            ? StartOfRound.Instance
            : throw new ToolException("No game is running; start_session starts one");

        public static PlayerControllerB Me => GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null
            ? GameNetworkManager.Instance.localPlayerController
            : throw new ToolException("There is no player yet");

        public static TimeOfDay Clock => TimeOfDay.Instance;

        public static Vector3 Feet => Me.transform.position;

        /// <summary>Able to act. Not once these tools have been replaced, which ends every move still running.</summary>
        public static bool Alive => !Controls.Replaced && !Me.isPlayerDead && Me.isPlayerControlled;

        public static bool OnShip => Me.isInHangarShipRoom;

        /// <summary>On the ground of a moon, with the ship standing there.</summary>
        public static bool Landed => Round.shipHasLanded && !Round.shipIsLeaving && !Round.inShipPhase;

        /// <summary>In the slots of the mouse wheel, and in the one the game keeps for a tool.</summary>
        public static List<GrabbableObject> Carried => Me.ItemSlots.Append(Me.ItemOnlySlot).Where(i => i != null).ToList();

        public static int FreeSlots => Me.ItemSlots.Count(i => i == null);

        public static List<GrabbableObject> Scrap => Object
            .FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None)
            .Where(i => i.itemProperties.isScrap && !i.deactivated)
            .ToList();

        /// <summary>Scrap lying in the ship's room. What lies on the deck outside it is gone when the ship leaves.</summary>
        public static List<GrabbableObject> Stored => Scrap.Where(i => i.isInShipRoom && !i.isHeld).ToList();

        public static List<EnemyAI> Enemies => RoundManager.Instance.SpawnedEnemies
            .Where(e => e != null && !e.isEnemyDead)
            .ToList();

        /// <summary>How far the day has come: 0 at landing time, 1 at midnight.</summary>
        public static float DayPart => Clock.normalizedTimeOfDay;

        public static string ClockText()
        {
            var minutes = (int)(Clock.normalizedTimeOfDay * (60f * Clock.numberOfHours)) + 360;
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }
    }
}
