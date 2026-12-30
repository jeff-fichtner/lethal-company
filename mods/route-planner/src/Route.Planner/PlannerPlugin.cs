using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Route.Planner.Thinking;

namespace Route.Planner
{
    /// <summary>Gives the bots of Lethal Bots a plan for the day: which scrap, in what order, and when to head back.</summary>
    [BepInPlugin("route.planner", "Route planner", "1.0.0")]
    [BepInDependency(LethalBots.Plugin.ModGUID)]
    [BepInProcess("Lethal Company.exe")]
    public sealed class PlannerPlugin : BaseUnityPlugin
    {
        public static ManualLogSource Log = null!;

        private ConfigEntry<bool>? _steers;

        private void Awake()
        {
            Log = Logger;
            _steers = Config.Bind("Planner", "Steers the bots", true, "Off: the bots search by themselves, as they do without this mod");
            var pace = new Pace
            {
                Hands = 4,
                MetresPerSecond = Config.Bind("Pace", "Metres per second", 3.5f, "How fast a bot gets along with empty hands, its rests included").Value,
                SecondsPerPiece = Config.Bind("Pace", "Seconds per piece", 2f, "Picking a piece up").Value,
                SecondsPerDoor = Config.Bind("Pace", "Seconds per door", 4f, "Going in or out of the facility").Value,
                SecondsAtShip = Config.Bind("Pace", "Seconds at the ship", 15f, "Putting a load down and setting out again").Value,
                SwapsBothHanded = true,
            };
            Advisor.Start(Logger, pace, () => _steers.Value);
            var harmony = new Harmony(Info.Metadata.GUID);
            harmony.PatchAll(typeof(BotPatches));
            harmony.PatchAll(typeof(BotRepairs));
            harmony.PatchAll(typeof(TurretSight));
            Logger.LogInfo(_steers.Value ? "Steering the bots" : "Switched off: the bots search by themselves");
        }
    }
}
