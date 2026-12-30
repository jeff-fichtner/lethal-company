using System.Linq;
using Live.Protocol;

namespace Live.Tools.Fair
{
    /// <summary>What stays open in a counted game: orders to the fair player, and what stands on a player's own screens.</summary>
    public static class PlayTools
    {
        [LiveTool("count_game", "Makes this new game a counted one: only the fair tools answer, on this save and this build, also after a restart, until counted-game.json is taken out of the saves folder. The first tool to call after start_session on a save that isn't there yet.", Fair = true)]
        public static object Count([Arg("The name of the run")] string run)
        {
            var round = Here.Round;
            var clock = Here.Clock;
            var credits = UnityEngine.Object.FindObjectOfType<Terminal>().groupCredits;
            var notNew = !round.inShipPhase ? "the ship isn't in orbit"
                : round.gameStats.daysSpent != 0 ? $"{round.gameStats.daysSpent} days are played"
                : clock.timesFulfilledQuota != 0 || clock.profitQuota != clock.quotaVariables.startingQuota || clock.quotaFulfilled != 0 ? "the first quota isn't the one that runs"
                : clock.daysUntilDeadline != clock.quotaVariables.deadlineDaysAmount ? $"{clock.daysUntilDeadline} days are left"
                : credits != clock.quotaVariables.startingCredits ? $"there are {credits} credits"
                : Here.Stored.Count != 0 ? "there is scrap aboard"
                : UnityEngine.Time.timeScale != 1 ? "the game's speed is changed"
                : round.overrideRandomSeed ? "the seed is chosen"
                : null;
            CountedGame.Now!.Begin(GameNetworkManager.Instance.saveFileNum + 1, run, notNew);
            CountedGame.Now.Saved(SessionTools.Holds());
            return new { counted = true, save = CountedGame.Now.Save };
        }

        [LiveTool("fair_day", "Starts a day's work on the moon the ship stands on. It runs on its own; fair_run tells how it goes.", Fair = true)]
        public static object Day([Arg("The part of the day by which to be aboard for good")] float aboard = 0.54f, [Arg("The entrance to begin with; 0 is the main one")] int entrance = 0, [Arg("Whether something was ordered that the drop ship brings")] bool fetch = false, [Arg("What the day has to bring: once that much is aboard, no risk is taken for more")] int enough = 9999)
        {
            if (!Here.Landed)
            {
                throw new ToolException("The ship stands on no moon");
            }
            Player.Start(Player.Day(aboard, entrance, fetch, enough));
            return new { started = Player.Busy };
        }

        [LiveTool("fair_sell", "At the Company: carries scrap to the counter that brings the credits wanted, and rings. It runs on its own; fair_run tells how it goes.", Fair = true)]
        public static object Sell([Arg("The credits to bring in; more than everything is worth sells everything, and 0 only rings for what lies on the counter")] int wanted)
        {
            if (!Here.Landed || Eyes.Fixture<DepositItemsDesk>() == null)
            {
                throw new ToolException("The ship doesn't stand at the Company");
            }
            Player.Start(Player.Sell(wanted));
            return new { started = Player.Busy };
        }

        [LiveTool("fair_known", "What the fair player knows of the place it is in: the things it noticed, and the openings left with the metres to them (none where it can't get).", Fair = true)]
        public static object Known()
        {
            var known = Eyes.Known;
            var ground = known.Ground.From(Eyes.Of(Here.Feet), Here.Me.twoHanded, Eyes.Dangers());
            return new
            {
                at = StateTools.Round(Here.Feet),
                things = known.Things.Select(t => $"{t.Sort} {t.Name} {t.Place.X:0.0},{t.Place.Y:0.0},{t.Place.Z:0.0} worth {t.Worth} doing {t.Doing} metres {ground.To(t.Place):0}{(known.GivenUp(t.Id) ? " given up" : "")}"),
                openings = known.Ground.Openings().Select(o => $"{o.place.X:0.0},{o.place.Y:0.0},{o.place.Z:0.0} size {o.size} metres {ground.To(o.place):0}"),
                seen = known.Ground.Count,
                reached = ground.All().Count(),
            };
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
                broke = Player.Broke,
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
                fired = round.firingPlayersCutsceneRunning,
                alive = !me.isPlayerDead,
                me.health,
                inside = me.isInsideFactory,
                aboard = Here.OnShip,
                carries = Here.Carried.Select(i => $"{i.itemProperties.itemName} ({i.scrapValue})"),
                ship = new { count = Here.Stored.Count, value = Here.Stored.Sum(i => i.scrapValue) },
                tools = Eyes.Tools(round.middleOfShipNode.position, 9).Where(t => t.isInShipRoom).Concat(Here.Carried.Where(i => !i.itemProperties.isScrap)).Select(i => i.itemProperties.itemName),
                ground = Eyes.Open ? Eyes.Inside.Ground.Count : 0,
                told = Player.Told.Skip(from),
                lines = Player.Told.Count,
            };
        }
    }
}
