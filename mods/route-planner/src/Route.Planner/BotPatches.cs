using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LethalBots.AI;
using LethalBots.AI.AIStates;
using UnityEngine;

namespace Route.Planner
{
    /// <summary>The three decisions of a bot's search the planner makes. Walking, grabbing and fleeing stay the bot's own.</summary>
    [HarmonyPatch]
    internal static class BotPatches
    {
        /// <summary>Which piece to fetch: the plan's next one, wherever it is, in place of the nearest in sight.</summary>
        [HarmonyPatch(typeof(LethalBotAI), nameof(LethalBotAI.LookingForObjectToGrab))]
        [HarmonyPrefix]
        private static bool NextPiece(LethalBotAI __instance, ref GrabbableObject? __result)
        {
            if (!(__instance.State is SearchingForScrapState) || __instance.isOutside)
            {
                return true;
            }
            var advice = Advisor.For(__instance);
            if (advice == null)
            {
                return true;
            }
            __result = null;
            if (advice.Piece == null || WaitsForElevator(__instance, advice.Piece))
            {
                return false;
            }
            if (__instance.IsGrabbableObjectGrabbable(advice.Piece))
            {
                __result = advice.Piece;
            }
            else
            {
                Advisor.Refuse(__instance, advice.Piece);
            }
            return false;
        }

        /// <summary>Whether to head back, or to stay aboard for the day: when the plan has no piece next.</summary>
        [HarmonyPatch(typeof(AIState), nameof(AIState.ShouldReturnToShip))]
        [HarmonyPostfix]
        private static void HeadBack(AIState __instance, ref bool __result)
        {
            if (!__result && (__instance is SearchingForScrapState || __instance is ChillAtShipState))
            {
                __result = Advisor.For(__instance.ai)?.Home ?? false;
            }
        }

        /// <summary>Which entrance to go in by.</summary>
        [HarmonyPatch(typeof(AIState), "PickRandomEntrance", typeof(Vector3?), typeof(HashSet<EntranceTeleport>))]
        [HarmonyPrefix]
        private static bool WayIn(AIState __instance, HashSet<EntranceTeleport>? entrancesToAvoid, ref EntranceTeleport? __result)
        {
            if (!(__instance is SearchingForScrapState) || !__instance.ai.isOutside)
            {
                return true;
            }
            var door = Advisor.For(__instance.ai)?.Door;
            var entrance = LethalBotAI.EntrancesTeleportArray.FirstOrDefault(e => e != null && e.isEntranceToBuilding && e.entranceId == door);
            if (entrance == null || (entrancesToAvoid != null && entrancesToAvoid.Contains(entrance)))
            {
                return true;
            }
            __result = entrance;
            return false;
        }

        /// <summary>At the top of the mineshaft the bot rides down by itself once it has nothing to fetch up there.</summary>
        private static bool WaitsForElevator(LethalBotAI bot, GrabbableObject piece)
        {
            return LethalBotAI.ElevatorScript != null
                && (bot.IsInElevatorStartRoom || bot.IsInsideElevator)
                && !bot.IsValidPathToTarget(piece.transform.position, false, maxRangeToEnd: bot.NpcController.Npc.grabDistance);
        }
    }
}
