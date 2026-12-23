using System.Linq;
using HarmonyLib;
using LethalBots.AI;
using LethalBots.AI.AIStates;

namespace Route.Planner
{
    /// <summary>Mends what keeps a bot of Lethal Bots from finishing a day.</summary>
    [HarmonyPatch]
    internal static class BotRepairs
    {
        /// <summary>
        /// A bot looks for a safe way by its own list of places, which it only makes anew when it goes through an
        /// entrance. The Company has none, so the places there are those of the moon before, which are gone, and the
        /// search ends in an error it doesn't start again from.
        /// </summary>
        [HarmonyPatch(typeof(AIState), "StartSafePathCoroutine")]
        [HarmonyPrefix]
        private static void KnowsThisMoon(AIState __instance)
        {
            var bot = __instance.ai;
            if (bot.allAINodes.Any(place => place == null))
            {
                bot.SetEnemyOutside(bot.isOutside);
            }
        }

        /// <summary>
        /// A bot in the mineshaft's elevator stays in it while it moves. By its own rules a moving elevator is no way
        /// out, so it takes itself for lost, walks out as the elevator leaves, and calls it again.
        /// </summary>
        [HarmonyPatch(typeof(LethalBotAI), nameof(LethalBotAI.UseElevator))]
        [HarmonyPostfix]
        private static void StaysInElevator(LethalBotAI __instance, ref bool __result)
        {
            var elevator = LethalBotAI.ElevatorScript;
            if (!__result && elevator != null && !elevator.elevatorFinishedMoving && __instance.IsInsideElevator)
            {
                __instance.SetDestinationToPositionLethalBotAI(elevator.elevatorInsidePoint.position);
                __instance.StopMoving();
                __result = true;
            }
        }

        /// <summary>
        /// One key is enough. A bot with its hands full of keys turns back to the ship, finds it has no scrap to
        /// bring, turns round to search, and so on without taking a step.
        /// </summary>
        [HarmonyPatch(typeof(LethalBotAI), nameof(LethalBotAI.LookingForObjectToGrab))]
        [HarmonyPostfix]
        private static void OneKey(LethalBotAI __instance, ref GrabbableObject? __result)
        {
            if (__result is KeyItem && __instance.NpcController.Npc.ItemSlots.Any(item => item is KeyItem))
            {
                __result = null;
            }
        }
    }
}
