using System;
using System.Collections;
using System.Linq;
using Live.Protocol;
using Live.Tools.Thinking;
using UnityEngine;

namespace Live.Tools
{
    /// <summary>Tells what happens in the game as it happens.</summary>
    public static class EventTools
    {
        private const float LooksEvery = 0.25f;
        private const float Near = 25f;

        // The caller's connection is kept open for ten minutes at most.
        private const int LongestWait = 300;

        private static readonly Feed Feed = new Feed();
        private static Glance? _last;
        private static bool _on;
        private static float _next;

        [LiveTool("events", "What happened since an event's number: landings, hours, items taken and let go, health, deaths, monsters near, scrap aboard, credits, quota. With wait, the answer comes as soon as something happens. The first call starts the watch.")]
        public static IEnumerator Events(
            [Arg("The number of the last event already read; 0 for all that are kept")] int after = 0,
            [Arg("Seconds to wait for something to happen, 300 at most")] int wait = 0,
            [Arg("Only these kinds: phase, hour, place, item, health, death, monster, crew, ship, money, quota")] string[]? kinds = null)
        {
            if (wait < 0 || wait > LongestWait)
            {
                throw new ToolException($"wait is 0 to {LongestWait} seconds");
            }
            var unknown = (kinds ?? new string[0]).Except(Happenings.Kinds).ToList();
            if (unknown.Count > 0)
            {
                throw new ToolException($"There is no kind {string.Join(", ", unknown)}; the kinds are {string.Join(", ", Happenings.Kinds)}");
            }
            _ = Controls.Body;
            _on = true;
            var until = Time.realtimeSinceStartup + wait;
            while (Feed.After(after, kinds).Count == 0 && Time.realtimeSinceStartup < until && !Controls.Replaced)
            {
                yield return null;
            }
            yield return new Answer(new
            {
                events = Feed.After(after, kinds).Select(e => new { n = e.Number, time = e.Clock, kind = e.Kind, what = e.What }),
                latest = Feed.Latest,
                lost = Feed.Lost(after) > 0 ? Feed.Lost(after) : (int?)null,
                note = after > Feed.Latest ? "The numbers started again: these tools were loaded anew" : null,
            });
        }

        /// <summary>Once a frame.</summary>
        internal static void Tick()
        {
            if (!_on || Time.realtimeSinceStartup < _next)
            {
                return;
            }
            _next = Time.realtimeSinceStartup + LooksEvery;
            if (StartOfRound.Instance == null || GameNetworkManager.Instance == null || GameNetworkManager.Instance.localPlayerController == null)
            {
                _last = null;
                return;
            }
            var now = Look();
            if (_last != null)
            {
                foreach (var happening in Happenings.Between(_last, now))
                {
                    Feed.Add(happening, now.Phase == "orbit" ? "orbit" : Here.ClockText());
                }
            }
            _last = now;
        }

        private static Glance Look()
        {
            var round = Here.Round;
            var me = Here.Me;
            var clock = Here.Clock;
            var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
            var phase = StateTools.Phase(round);
            return new Glance
            {
                Phase = phase,
                Moon = round.currentLevel.PlanetName,
                Weather = round.currentLevel.currentWeather.ToString(),
                Hour = phase == "landed" ? Mathf.FloorToInt(clock.normalizedTimeOfDay * clock.numberOfHours) + 6 : (int?)null,
                Alive = !me.isPlayerDead && me.isPlayerControlled,
                Health = me.health,
                Area = me.isInsideFactory ? "inside" : me.isInHangarShipRoom ? "ship" : "outside",
                Carried = Here.Carried.ToDictionary(i => i.GetInstanceID(), i => $"{i.itemProperties.itemName} ({i.scrapValue})"),
                Monsters = Here.Enemies
                    .Where(e => e.isOutside != me.isInsideFactory && Vector3.Distance(e.transform.position, me.transform.position) < Near)
                    .ToDictionary(e => e.GetInstanceID(), e => new Monster(e.enemyType.enemyName, e.targetPlayer == me && e.movingTowardsTargetPlayer)),
                Crew = round.allPlayerScripts
                    .Where(p => p != me && p.isPlayerControlled && !p.isPlayerDead)
                    .Select(p => p.playerUsername)
                    .ToList(),
                // What lies on the deck outside the room is gone when the ship leaves.
                ShipScrap = Here.Stored.Where(i => i.isInShipRoom).Sum(i => i.scrapValue),
                Credits = terminal != null ? terminal.groupCredits : 0,
                Quota = clock.profitQuota,
                Sold = clock.quotaFulfilled,
                QuotasDone = clock.timesFulfilledQuota,
                DaysLeft = clock.daysUntilDeadline,
            };
        }
    }
}
