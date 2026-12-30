using System.Collections.Generic;
using System.Linq;
using Live.Protocol;
using UnityEngine;

namespace Live.Tools
{
    public static class StateTools
    {
        [LiveTool("game_state", "Where the run stands: quota, day, clock, credits, the ship, the player and what it carries.")]
        public static object Now()
        {
            var round = Here.Round;
            var me = Here.Me;
            var clock = Here.Clock;
            var terminal = Object.FindObjectOfType<Terminal>();
            return new
            {
                quota = clock.profitQuota,
                sold = clock.quotaFulfilled,
                quotasDone = clock.timesFulfilledQuota,
                daysLeft = clock.daysUntilDeadline,
                buyingRate = round.companyBuyingRate,
                credits = terminal != null ? terminal.groupCredits : (int?)null,
                daysPlayed = round.gameStats.daysSpent,
                moon = round.currentLevel.PlanetName,
                weather = round.currentLevel.currentWeather.ToString(),
                phase = Phase(round),
                time = Here.ClockText(),
                dayPart = clock.normalizedTimeOfDay,
                player = new
                {
                    at = Round(me.transform.position),
                    alive = Here.Alive,
                    me.health,
                    stamina = me.sprintMeter,
                    weight = me.carryWeight,
                    inside = me.isInsideFactory,
                    onShip = me.isInHangarShipRoom,
                    carries = Here.Carried.Select(i => $"{i.itemProperties.itemName} ({i.scrapValue})"),
                },
                shipScrap = new { count = Here.Stored.Count, value = Here.Stored.Sum(i => i.scrapValue) },
                seed = round.randomMapSeed,
            };
        }

        [LiveTool("surroundings", "Everything that matters on this moon: scrap not yet on the ship, monsters, traps and ways in and out, each with its distance.")]
        public static object Surroundings()
        {
            return new
            {
                scrap = Here.Scrap
                    .Where(i => !i.isInShipRoom && !i.isHeld)
                    .OrderBy(i => Distance(i.transform.position))
                    .Select(i => new { i.itemProperties.itemName, value = i.scrapValue, i.itemProperties.twoHanded, weight = i.itemProperties.weight, at = Round(i.transform.position), far = Distance(i.transform.position), inside = i.isInFactory }),
                monsters = Here.Enemies
                    .OrderBy(e => Distance(e.transform.position))
                    .Select(e => new { e.enemyType.enemyName, state = e.currentBehaviourStateIndex, at = Round(e.transform.position), far = Distance(e.transform.position), outside = e.isOutside, hunting = e.targetPlayer != null }),
                traps = Hazards().Select(h => new { h.kind, at = Round(h.at), far = Distance(h.at) }),
                exits = Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None)
                    .OrderBy(e => e.entranceId)
                    .Select(e => new { id = e.entranceId, side = e.isEntranceToBuilding ? "outside" : "inside", at = Round(e.entrancePoint.position), far = Distance(e.entrancePoint.position) }),
            };
        }

        internal static IEnumerable<(string kind, Vector3 at)> Hazards()
        {
            foreach (var mine in Object.FindObjectsByType<Landmine>(FindObjectsSortMode.None))
            {
                if (!mine.hasExploded)
                {
                    yield return ("mine", mine.transform.position);
                }
            }
            foreach (var turret in Object.FindObjectsByType<Turret>(FindObjectsSortMode.None))
            {
                yield return ("turret", turret.transform.position);
            }
            foreach (var spikes in Object.FindObjectsByType<SpikeRoofTrap>(FindObjectsSortMode.None))
            {
                yield return ("spikes", Under(spikes.transform.position));
            }
        }

        /// <summary>The floor under a spike trap's plate, which hangs below the ceiling and comes down on it.</summary>
        private static Vector3 Under(Vector3 plate)
        {
            return Physics.Raycast(plate + (Vector3.down * 0.5f), Vector3.down, out var floor, 9f, LayerMask.GetMask("Room"), QueryTriggerInteraction.Ignore) ? floor.point : plate + (Vector3.down * 4.4f);
        }

        internal static string Phase(StartOfRound round)
        {
            return round.inShipPhase ? "orbit" : round.shipIsLeaving ? "leaving" : round.shipHasLanded ? "landed" : "landing";
        }

        internal static float[] Round(Vector3 v)
        {
            return new[] { Mathf.Round(v.x * 10) / 10, Mathf.Round(v.y * 10) / 10, Mathf.Round(v.z * 10) / 10 };
        }

        private static float Distance(Vector3 place)
        {
            return Mathf.Round(Vector3.Distance(place, Here.Feet) * 10) / 10;
        }
    }
}
