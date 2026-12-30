using System.Linq;
using Live.Protocol;
using UnityEngine;

namespace Live.Tools
{
    /// <summary>The ship as the game's save would hold it, to set beside a save file.</summary>
    public static class ShipTools
    {
        [LiveTool("ship", "In orbit, what saving now would write down: credits, quota, time left, moon, seed, every item lying in the ship with its place, and the furniture, upgrades and suits bought. Kinds are the game's own numbers, as in a save file.")]
        public static object Ship()
        {
            var round = Here.Round;
            if (!round.inShipPhase)
            {
                throw new ToolException("The game saves the run in orbit only; on a moon, game_state and surroundings tell what is where");
            }
            var clock = Here.Clock;
            var kinds = round.allItemsList.itemsList;
            var bought = round.unlockablesList.unlockables;
            return new
            {
                credits = Object.FindObjectOfType<Terminal>().groupCredits,
                quota = clock.profitQuota,
                filled = clock.quotaFulfilled,
                quotasMet = clock.timesFulfilledQuota,
                timeLeft = (int)clock.timeUntilDeadline,
                daysLeft = clock.daysUntilDeadline,
                moon = round.currentLevelID,
                moonName = round.currentLevel.PlanetName,
                seed = round.randomMapSeed,
                items = Object
                    .FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None)
                    .Where(i => !i.deactivated && !i.itemUsedUp && kinds.Contains(i.itemProperties))
                    .Select(i => new
                    {
                        kind = kinds.IndexOf(i.itemProperties),
                        name = i.itemProperties.itemName,
                        value = i.itemProperties.isScrap ? i.scrapValue : (int?)null,
                        detail = i.itemProperties.saveItemVariable ? i.GetItemDataToSave() : (int?)null,
                        at = StateTools.Round(i.transform.position),
                    }),
                bought = Enumerable
                    .Range(0, bought.Count)
                    .Where(i => bought[i].hasBeenUnlockedByPlayer || bought[i].hasBeenMoved || bought[i].inStorage)
                    .Select(i => new { kind = i, name = bought[i].unlockableName }),
            };
        }
    }
}
