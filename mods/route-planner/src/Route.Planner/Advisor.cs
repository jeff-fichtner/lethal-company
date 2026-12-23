using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using LethalBots.AI;
using LethalBots.Managers;
using Route.Planner.Thinking;
using UnityEngine;

namespace Route.Planner
{
    /// <summary>What a bot should do next, by its plan for the day.</summary>
    internal sealed class Advice
    {
        /// <summary>The piece to fetch, or null to go home: with its load, or because nothing more fits in the day.</summary>
        public GrabbableObject? Piece { get; set; }

        /// <summary>The number of the entrance to go in by, for a bot outside.</summary>
        public int? Door { get; set; }

        public bool Home => Piece == null;
    }

    /// <summary>Plans each bot's day and keeps the plan up to date with what happens to it.</summary>
    internal static class Advisor
    {
        private const float PlanLasts = 5f;
        private const float RefusedFor = 30f;

        // The facility is far below the ground.
        private const float Underground = -80f;

        private sealed class Current
        {
            public Advice Advice = new Advice();
            public List<GrabbableObject> Trip = new List<GrabbableObject>();
            public (bool inside, bool aboard, int free) For;
            public float Until;
            public string Told = "";
        }

        private static readonly Dictionary<LethalBotAI, Current> Plans = new Dictionary<LethalBotAI, Current>();
        private static readonly Dictionary<GrabbableObject, float> Refused = new Dictionary<GrabbableObject, float>();
        private static readonly Distances Ways = new Distances();

        private static readonly AccessTools.FieldRef<LethalBots.Configs.Config> BotSettings =
            AccessTools.StaticFieldRefAccess<LethalBots.Configs.Config>(AccessTools.Field(typeof(LethalBots.Plugin), "Config"));

        private static ManualLogSource _log = null!;
        private static Pace _pace = null!;
        private static Func<bool> _steers = null!;
        private static int _day;

        // The bot's own rules ask whether to head back too, and while a plan is being made they get the bot's answer.
        private static bool _planning;

        public static void Start(ManualLogSource log, Pace pace, Func<bool> steers)
        {
            _log = log;
            _pace = pace;
            _steers = steers;
        }

        /// <summary>What to do next, or null where the planner has no say: in orbit, at the Company, or switched off.</summary>
        public static Advice? For(LethalBotAI bot)
        {
            var round = StartOfRound.Instance;
            if (_planning
                || !_steers()
                || !round.shipHasLanded
                || round.shipIsLeaving
                || round.inShipPhase
                || LethalBotManager.AreWeAtTheCompanyBuilding()
                || !RoundManager.Instance.dungeonFinishedGeneratingForAllPlayers)
            {
                return null;
            }
            if (_day != round.gameStats.daysSpent + (round.randomMapSeed * 31))
            {
                _day = round.gameStats.daysSpent + (round.randomMapSeed * 31);
                Plans.Clear();
                Refused.Clear();
                Ways.Forget();
            }
            if (!Plans.TryGetValue(bot, out var plan))
            {
                plan = new Current();
                Plans[bot] = plan;
            }
            var npc = bot.NpcController.Npc;
            var now = (!bot.isOutside, npc.isInHangarShipRoom || npc.isInElevator, FreeHands(npc));
            var piece = plan.Advice.Piece;
            if (Time.realtimeSinceStartup > plan.Until || now != plan.For || (piece != null && !Lies(piece)))
            {
                _planning = true;
                try
                {
                    Renew(bot, plan);
                }
                finally
                {
                    _planning = false;
                }
                plan.For = now;
                plan.Until = Time.realtimeSinceStartup + PlanLasts;
            }
            return plan.Advice;
        }

        /// <summary>Leaves a piece out for a while, the second time for the day: the bot can't take it as things stand.</summary>
        public static void Refuse(LethalBotAI bot, GrabbableObject piece)
        {
            _log.LogInfo($"{bot.NpcController.Npc.playerUsername}: can't take {Name(piece)} now");
            Refused[piece] = Refused.ContainsKey(piece) ? float.PositiveInfinity : Time.realtimeSinceStartup + RefusedFor;
            Plans[bot].Until = 0;
        }

        private static void Renew(LethalBotAI bot, Current plan)
        {
            var watch = Stopwatch.StartNew();
            var npc = bot.NpcController.Npc;
            var feet = npc.transform.position;
            var inside = !bot.isOutside;
            var ship = StartOfRound.Instance.middleOfShipNode.position;
            var taken = new HashSet<GrabbableObject>(Plans
                .Where(p => p.Key != bot && p.Key != null && !p.Key.NpcController.Npc.isPlayerDead)
                .SelectMany(p => p.Value.Trip));
            var pieces = LethalBotManager.grabbableObjectsInMap
                .Where(p => p != null && Lies(p) && !taken.Contains(p) && !bot.IsGrabbableObjectBlackListed(p))
                .ToList();
            var doors = Doors();

            var between = new float[pieces.Count, pieces.Count];
            var doorToPiece = new float[doors.Count, pieces.Count];
            var pieceToDoor = new float[pieces.Count, doors.Count];
            for (var i = 0; i < pieces.Count; i++)
            {
                var place = pieces[i].transform.position;
                for (var j = 0; j < pieces.Count; j++)
                {
                    between[i, j] = i == j ? 0 : Ways.Known(bot, place, pieces[j].transform.position);
                }
                for (var d = 0; d < doors.Count; d++)
                {
                    doorToPiece[d, i] = Ways.Down(bot, doors[d].inside.entrancePoint.position, place);
                    pieceToDoor[i, d] = Ways.Up(bot, place, doors[d].inside.entrancePoint.position);
                }
            }
            var map = new DayMap(
                pieces.Select(Seen).ToList(),
                between,
                doorToPiece,
                pieceToDoor,
                doors.Select(d => Ways.Measure(bot, ship, d.outside.entrancePoint.position)).ToArray());
            var standing = new Standing
            {
                Inside = inside,
                ToPiece = inside ? pieces.Select(p => Ways.Measure(bot, feet, p.transform.position)).ToArray() : new float[0],
                ToDoor = doors.Select(d => Ways.Measure(bot, feet, (inside ? d.inside : d.outside).entrancePoint.position)).ToArray(),
                FreeHands = FreeHands(npc),
                Carrying = bot.HasScrapInInventory(),
                HoldsBothHands = npc.twoHanded,
                Weight = npc.carryWeight - 1,
                SecondsLeft = SecondsLeft(),
            };
            if (inside && LethalBotAI.ElevatorScript != null)
            {
                OverTheElevator(bot, standing, pieces, doors);
            }
            if (plan.Told != "" && standing.ToDoor.Concat(standing.ToPiece).All(float.IsInfinity))
            {
                // No way leads from here while the bot is in the air, as on a jump or a ladder: the plan stands until it lands.
                return;
            }

            var day = DayPlanner.Plan(map, standing, _pace);
            var next = day.Trips.FirstOrDefault();
            plan.Trip = next == null ? new List<GrabbableObject>() : next.Pieces.Select(i => pieces[i]).ToList();
            plan.Advice = new Advice
            {
                Piece = plan.Trip.FirstOrDefault(),
                Door = next?.Door == null ? (int?)null : doors[next.Door.Value].outside.entranceId,
            };
            var told = $"{(inside ? "inside" : "outside")}, next {(plan.Advice.Home ? "home" : string.Join(", ", plan.Trip.Select(Name)))}"
                + (plan.Advice.Door == null ? "" : $" by entrance {plan.Advice.Door}");
            if (told != plan.Told)
            {
                plan.Told = told;
                _log.LogInfo($"{npc.playerUsername}: {told}; {day.Value} more in {day.Trips.Count} trips and {day.Seconds:0} of {standing.SecondsLeft:0} s, from {pieces.Count} pieces worth {pieces.Sum(p => p.scrapValue)} ({watch.ElapsedMilliseconds} ms)");
            }
        }

        /// <summary>Where the stairs don't lead, a bot at the top reaches the pieces below by the elevator, and one below the doors above.</summary>
        private static void OverTheElevator(LethalBotAI bot, Standing standing, List<GrabbableObject> pieces, List<(EntranceTeleport outside, EntranceTeleport inside)> doors)
        {
            var elevator = LethalBotAI.ElevatorScript!;
            var feet = bot.NpcController.Npc.transform.position;
            var toTop = bot.IsInElevatorStartRoom || bot.IsInsideElevator ? 0 : float.PositiveInfinity;
            var toBottom = Ways.Measure(bot, feet, elevator.elevatorBottomPoint.position);
            for (var i = 0; i < pieces.Count; i++)
            {
                if (float.IsInfinity(standing.ToPiece[i]))
                {
                    standing.ToPiece[i] = toTop + Distances.ElevatorRide + Ways.Known(bot, elevator.elevatorBottomPoint.position, pieces[i].transform.position);
                }
            }
            for (var d = 0; d < doors.Count; d++)
            {
                if (float.IsInfinity(standing.ToDoor[d]))
                {
                    standing.ToDoor[d] = toBottom + Distances.ElevatorRide + Ways.Known(bot, elevator.elevatorTopPoint.position, doors[d].inside.entrancePoint.position);
                }
            }
        }

        /// <summary>Until the bots are to be aboard, which is a setting of Lethal Bots.</summary>
        private static float SecondsLeft()
        {
            var clock = TimeOfDay.Instance;
            var part = BotSettings().ReturnToShipTime.Value - clock.normalizedTimeOfDay;
            return part * clock.totalTime / (clock.globalTimeSpeedMultiplier * clock.currentLevel.DaySpeedMultiplier);
        }

        private static List<(EntranceTeleport outside, EntranceTeleport inside)> Doors()
        {
            var all = LethalBotAI.EntrancesTeleportArray.Where(e => e != null).ToList();
            return all
                .Where(e => e.isEntranceToBuilding)
                .Select(e => (outside: e, inside: all.FirstOrDefault(o => !o.isEntranceToBuilding && o.entranceId == e.entranceId)))
                .Where(d => d.inside != null)
                .OrderBy(d => d.outside.entranceId)
                .ToList();
        }

        /// <summary>Scrap lying in the facility for anyone to take.</summary>
        private static bool Lies(GrabbableObject piece)
        {
            return ItemsManager.IsItemScrap(piece)
                && !piece.isHeld
                && !piece.isPocketed
                && !piece.deactivated
                && piece.grabbable
                && !piece.isInShipRoom
                && !piece.isInElevator
                && piece.transform.position.y < Underground
                && !(Refused.TryGetValue(piece, out var until) && Time.realtimeSinceStartup < until);
        }

        private static Piece Seen(GrabbableObject piece)
        {
            return new Piece(Name(piece), piece.scrapValue, Mathf.Max(0, piece.itemProperties.weight - 1), piece.itemProperties.twoHanded);
        }

        private static int FreeHands(PlayerControllerB npc)
        {
            return npc.ItemSlots
                .Take(LethalBotAI.GetInventorySize(npc))
                .Count(i => i == null);
        }

        private static string Name(GrabbableObject piece)
        {
            return $"{piece.itemProperties.itemName} ({piece.scrapValue})";
        }
    }
}
