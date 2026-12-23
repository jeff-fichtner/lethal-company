using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LethalBots.AI;
using LethalBots.Constants;
using NavMeshLib;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Route.Planner
{
    /// <summary>
    /// The floor turrets can shoot at, marked on the map the bots walk on. The planner takes it for closed, and the
    /// bots themselves go a long way round it. Monsters walk on a map of their own, which stays as it is.
    /// </summary>
    [HarmonyPatch]
    internal static class TurretSight
    {
        // Lethal Bots marks mines, quicksand and bridges with 26 to 29.
        private const int Area = 30;
        private const float Cost = 100f;

        private const float Range = 30f;
        private const float Cell = 1f;
        private const float BesideSight = 0.5f;
        private const float DegreesBeside = 5f;
        private const float StandingHeight = 2.6f;

        public const int Mask = 1 << Area;

        /// <summary>Goes before Lethal Bots, which makes the map anew once it has marked the mines.</summary>
        [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.SpawnMapObjects))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        private static void Mark(RoundManager __instance)
        {
            var turrets = Object.FindObjectsByType<Turret>(FindObjectsSortMode.None);
            if (turrets.Length == 0)
            {
                return;
            }
            Physics.SyncTransforms();
            var dungeon = __instance.dungeonGenerator.Generator.CurrentDungeon.transform;
            foreach (var turret in turrets)
            {
                var strips = Seen(turret).ToList();
                foreach (var strip in strips)
                {
                    Cover(strip, dungeon);
                }
                PlannerPlugin.Log.LogInfo($"Turret at {turret.transform.position}: {strips.Sum(s => s.size.x - (2 * BesideSight)):0} square metres in its sight");
            }
            if (Object.FindObjectsByType<Landmine>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0)
            {
                NavMeshUtil.RebakeDunGenNavMesh();
            }
        }

        [HarmonyPatch(typeof(AIState), nameof(AIState.SetAreaCostsForBot))]
        [HarmonyPostfix]
        private static void GoRound(AIState __instance)
        {
            var agent = __instance.ai.agent;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.SetAreaCost(Area, Cost);
            }
        }

        /// <summary>What a turret sees as it turns, at the height it shoots, in strips one cell deep.</summary>
        private static IEnumerable<Bounds> Seen(Turret turret)
        {
            var eye = turret.centerPoint.position;
            var ahead = Vector3.ProjectOnPlane(turret.forwardFacingPos.forward, Vector3.up);
            var cells = Mathf.CeilToInt(Range / Cell);
            for (var z = -cells; z <= cells; z++)
            {
                int? from = null;
                for (var x = -cells; x <= cells + 1; x++)
                {
                    var to = new Vector3(x * Cell, 0, z * Cell);
                    var seen = x <= cells
                        && to.magnitude <= Range
                        && Vector3.Angle(to, ahead) <= turret.rotationRange + DegreesBeside
                        && InSight(eye, eye + to);
                    if (seen)
                    {
                        from ??= x;
                    }
                    else if (from != null)
                    {
                        var length = (x - from.Value) * Cell;
                        var middle = eye + new Vector3((from.Value + x - 1) * Cell / 2, -StandingHeight / 2, z * Cell);
                        yield return new Bounds(middle, new Vector3(length + (2 * BesideSight), StandingHeight, Cell + (2 * BesideSight)));
                        from = null;
                    }
                }
            }
        }

        /// <summary>Doors don't count as cover: the bots open them.</summary>
        private static bool InSight(Vector3 eye, Vector3 place)
        {
            var way = place - eye;
            return Physics
                .RaycastAll(eye, way.normalized, way.magnitude, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore)
                .All(hit => hit.collider.GetComponentInParent<DoorLock>() != null || hit.collider.GetComponentInParent<Turret>() != null);
        }

        private static void Cover(Bounds strip, Transform dungeon)
        {
            var cover = new GameObject("TurretSight") { layer = LayerMask.NameToLayer("NavigationSurface") };
            cover.transform.position = strip.center;
            var volume = cover.AddComponent<NavMeshModifierVolume>();
            volume.area = Area;
            volume.center = Vector3.zero;
            volume.size = strip.size;
            AccessTools.Field(typeof(NavMeshModifierVolume), "m_AffectedAgents").SetValue(volume, new List<int> { Const.LETHAL_BOT_NAV_SETTINGS_ID });
            cover.transform.SetParent(dungeon, true);
        }
    }
}
