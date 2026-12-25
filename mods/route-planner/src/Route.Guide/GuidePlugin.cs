using BepInEx;
using BepInEx.Configuration;
using Route.Guide.Thinking;
using Route.Planner.Thinking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Route.Guide
{
    /// <summary>Shows the player the best way through the facility: a line on the floor, and a panel with the next thing to do.</summary>
    [BepInPlugin("route.guide", "Route guide", "1.0.0")]
    [BepInProcess("Lethal Company.exe")]
    public sealed class GuidePlugin : BaseUnityPlugin
    {
        /// <summary>The course shown now, for live control to read; null while there is none.</summary>
        public static Course? Course => GuideScreen.Course;

        /// <summary>What the panel says now; null while it is not shown.</summary>
        public static Words? Words => GuideScreen.Words;

        private void Awake()
        {
            var shown = Config.Bind("Guide", "Shown", true, "The line on the floor and the panel. The key below switches it too");
            var key = Config.Bind("Guide", "Key", Key.K, "Shows and hides the guide");
            var backBy = Config.Bind("Guide", "Back at the ship by", 18.5f, new ConfigDescription("The hour, in the game's time, by which the last load is to be aboard: 18.5 is half past six in the evening", new AcceptableValueRange<float>(8f, 23.5f)));
            var slots = Config.Bind("Guide", "Slots for scrap", 4, new ConfigDescription("How many item slots take scrap. The game gives 4; the ones reserved-slot mods add for tools come after these", new AcceptableValueRange<int>(1, 20)));
            var apparatus = Config.Bind("Guide", "Fetches the Apparatus", false, "Taking it turns off the facility's lights and can bring monsters");
            var pace = new Pace
            {
                MetresPerSecond = Config.Bind("Pace", "Metres per second", 3.5f, new ConfigDescription("How fast you get along with empty hands, rests and looking around included", new AcceptableValueRange<float>(0.5f, 20f))).Value,
                SecondsPerPiece = Config.Bind("Pace", "Seconds per piece", 2f, new ConfigDescription("Picking a piece up", new AcceptableValueRange<float>(0f, 120f))).Value,
                SecondsPerDoor = Config.Bind("Pace", "Seconds per door", 4f, new ConfigDescription("Going in or out of the facility", new AcceptableValueRange<float>(0f, 120f))).Value,
                SecondsAtShip = Config.Bind("Pace", "Seconds at the ship", 15f, new ConfigDescription("Putting a load down and setting out again", new AcceptableValueRange<float>(0f, 600f))).Value,
            };
            GuideScreen.Open(Logger, shown, key, backBy, new Eyes(slots.Value, apparatus.Value), new Thinking.Guide(new Ground(), pace));
            Logger.LogInfo(shown.Value ? $"Shown; {key.Value} hides it" : $"Hidden; {key.Value} shows it");
        }
    }
}
