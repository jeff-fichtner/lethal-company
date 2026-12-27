using System.Linq;
using Live.Protocol;

namespace Live.Tools.Fair
{
    /// <summary>What stays open in a counted game: orders to the fair player, and what stands on a player's own screens.</summary>
    public static class PlayTools
    {
        [LiveTool("count_game", "Makes this a counted game: until the game is closed, only the fair tools answer and the code stays as it is.", Fair = true)]
        public static object Count()
        {
            CountedGame.Lock();
            return new { counted = true };
        }

        [LiveTool("fair_day", "Starts a day's work on the moon the ship stands on. It runs on its own; fair_run tells how it goes.", Fair = true)]
        public static object Day([Arg("The part of the day by which to be aboard for good")] float aboard = 0.62f, [Arg("The entrance to begin with; 0 is the main one")] int entrance = 0)
        {
            if (!Here.Landed)
            {
                throw new ToolException("The ship stands on no moon");
            }
            Controls.Body.StartCoroutine(Player.Day(aboard, entrance));
            return new { started = Player.Busy };
        }

        [LiveTool("fair_run", "Where the run stands, as the player's own screens show it, and what the fair player did from a line on.", Fair = true)]
        public static object Run(int from = 0)
        {
            var round = Here.Round;
            var clock = Here.Clock;
            var me = Here.Me;
            var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
            return new
            {
                busy = Player.Busy,
                phase = StateTools.Phase(round),
                moon = round.currentLevel.PlanetName,
                time = Here.ClockText(),
                quota = clock.profitQuota,
                sold = clock.quotaFulfilled,
                quotasDone = clock.timesFulfilledQuota,
                daysLeft = clock.daysUntilDeadline,
                daysPlayed = round.gameStats.daysSpent,
                buyingRate = round.companyBuyingRate,
                credits = terminal.groupCredits,
                alive = !me.isPlayerDead,
                me.health,
                inside = me.isInsideFactory,
                carries = Here.Carried.Select(i => $"{i.itemProperties.itemName} ({i.scrapValue})"),
                ship = new { count = Here.Stored.Count, value = Here.Stored.Sum(i => i.scrapValue) },
                ground = Eyes.Open ? Eyes.Inside.Ground.Count : 0,
                told = Player.Told.Skip(from),
                lines = Player.Told.Count,
            };
        }
    }
}
