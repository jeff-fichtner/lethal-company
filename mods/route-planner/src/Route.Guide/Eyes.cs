using System.Collections.Generic;
using System.Linq;
using GameNetcodeStuff;
using Live.Tools;
using Live.Tools.Thinking;
using Route.Guide.Thinking;
using Route.Planner.Thinking;
using UnityEngine;
using Numbers = System.Numerics.Vector3;

namespace Route.Guide
{
    /// <summary>Reads the player, the scrap and the facility out of the running game.</summary>
    internal sealed class Eyes
    {
        // The facility is far below the ground.
        private const float Underground = -80f;
        private const float LooksEvery = 1f;

        // The game opens the walkable map behind a door a moment after the lock is off.
        private const float SettlesIn = 0.5f;

        private readonly int _slots;
        private readonly bool _withApparatus;
        private readonly Kit _kit = new Kit();
        private GrabbableObject[] _items = new GrabbableObject[0];
        private DoorLock[] _doors = new DoorLock[0];
        private Landmine[] _mines = new Landmine[0];
        private float _looked = float.NegativeInfinity;
        private (int day, int locked, int mines) _levelFor;
        private (int day, int locked, int mines) _seen;
        private float _seenAt;
        private Level? _level;

        public Eyes(int slots, bool withApparatus)
        {
            _slots = slots;
            _withApparatus = withApparatus;
        }

        public static PlayerControllerB? Me => GameNetworkManager.Instance == null ? null : GameNetworkManager.Instance.localPlayerController;

        /// <summary>On a moon with a facility, the ship standing there and the player able to walk.</summary>
        public static bool OnTheJob
        {
            get
            {
                var round = StartOfRound.Instance;
                return Me != null
                    && Me.isPlayerControlled
                    && !Me.isPlayerDead
                    && round != null
                    && round.shipHasLanded
                    && !round.shipIsLeaving
                    && !round.inShipPhase
                    && round.currentLevel.spawnEnemiesAndScrap
                    // The host's flag for everybody is not set in the games that join; this one is, once the facility and its walkable map are there.
                    && RoundManager.Instance.dungeonCompletedGenerating;
            }
        }

        public void Forget()
        {
            _level = null;
            _looked = float.NegativeInfinity;
        }

        /// <summary>
        /// Once a frame, shown or not, to see what the player takes along from the ship. The doors open some twenty
        /// seconds before the game counts the ship as landed, so this starts with the landing.
        /// </summary>
        public void Watch()
        {
            var round = StartOfRound.Instance;
            if (Me == null || !Me.isPlayerControlled || Me.isPlayerDead || round == null || round.inShipPhase || round.shipIsLeaving)
            {
                _kit.Forget();
                return;
            }
            _kit.Look(Me.isInHangarShipRoom, Me.ItemSlots.Where(i => i != null).Select(i => i.GetInstanceID()).ToList());
        }

        /// <summary>The facility, the same object as before until a door is unlocked, a mine is gone or the day is another.</summary>
        public Level Level()
        {
            if (Time.realtimeSinceStartup > _looked + LooksEvery)
            {
                _looked = Time.realtimeSinceStartup;
                _items = Object.FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None);
                _doors = Object.FindObjectsByType<DoorLock>(FindObjectsSortMode.None);
                _mines = Object.FindObjectsByType<Landmine>(FindObjectsSortMode.None);
            }
            var now = (StartOfRound.Instance.randomMapSeed, _doors.Count(d => d != null && d.isLocked), Mines().Count());
            if (now != _seen)
            {
                _seen = now;
                _seenAt = Time.realtimeSinceStartup;
            }
            var settled = Time.realtimeSinceStartup >= _seenAt + SettlesIn;
            if (_level == null || (now != _levelFor && settled))
            {
                _levelFor = now;
                _level = Read();
            }
            return _level;
        }

        public Scene Scene(float backBy)
        {
            var me = Me!;
            var slots = me.ItemSlots.Take(_slots).ToList();
            var clock = TimeOfDay.Instance;
            var weather = clock.globalTimeSpeedMultiplier * clock.currentLevel.DaySpeedMultiplier;
            return new Scene
            {
                Me = Of(me.transform.position),
                Inside = me.isInsideFactory,
                // Not the deck outside the room: what lies there is gone when the ship leaves.
                Aboard = me.isInHangarShipRoom,
                Things = _items.Where(Lies).Select(Seen).ToList(),
                Hands = slots.Count(i => i == null || IsLoad(i)),
                FreeHands = slots.Count(i => i == null),
                Carrying = slots.Any(i => i != null && IsLoad(i)),
                HoldsBothHands = me.twoHanded,
                Weight = Mathf.Max(0, me.carryWeight - 1),
                SecondsLeft = DayClock.SecondsUntil(backBy, clock.normalizedTimeOfDay, clock.numberOfHours, clock.totalTime, weather),
            };
        }

        /// <summary>What the quota lacks when all the scrap aboard is sold at the full price.</summary>
        public int ToQuota()
        {
            var aboard = _items
                .Where(i => i != null && IsScrap(i) && i.isInShipRoom)
                .Sum(i => i.scrapValue);
            return TimeOfDay.Instance.profitQuota - TimeOfDay.Instance.quotaFulfilled - aboard;
        }

        public static Numbers Of(Vector3 v)
        {
            return new Numbers(v.x, v.y, v.z);
        }

        public static Vector3 Of(Numbers v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }

        private Level Read()
        {
            WalkableMap.Forget();
            var entrances = Object.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None);
            var doors = entrances
                .Where(e => e.isEntranceToBuilding)
                .Select(e => (outside: e, inside: entrances.FirstOrDefault(o => !o.isEntranceToBuilding && o.entranceId == e.entranceId)))
                .Where(d => d.inside != null)
                .OrderBy(d => d.outside.entranceId)
                .Select(d => new DoorPair(d.outside.entranceId, Of(d.outside.entrancePoint.position), Of(d.inside!.entrancePoint.position)))
                .ToList();
            var elevator = RoundManager.Instance.currentMineshaftElevator;
            var lift = elevator == null ? null : new Lift(Of(elevator.elevatorTopPoint.position), Of(elevator.elevatorBottomPoint.position));
            var places = RoundManager.Instance.insideAINodes
                .Where(n => n != null)
                .Select(n => Of(n.transform.position))
                .ToList();
            return new Level(Of(StartOfRound.Instance.middleOfShipNode.position), doors, lift, Dangers().ToList(), places);
        }

        private IEnumerable<Landmine> Mines()
        {
            return _mines.Where(m => m != null && !m.hasExploded);
        }

        /// <summary>How far to keep from each trap, and what a metre within that is worth going round by.</summary>
        private IEnumerable<Danger> Dangers()
        {
            foreach (var mine in Mines())
            {
                yield return new Danger("mine", Of(mine.transform.position), 1.9f, 10);
            }
            foreach (var turret in Object.FindObjectsByType<Turret>(FindObjectsSortMode.None))
            {
                yield return new Danger("turret", Of(turret.transform.position), 9f, 8);
            }
            foreach (var spikes in Object.FindObjectsByType<SpikeRoofTrap>(FindObjectsSortMode.None))
            {
                yield return new Danger("spikes", Of(spikes.spikeTrapAnimator.transform.position), 2.2f, 10);
            }
        }

        private bool Lies(GrabbableObject item)
        {
            return item != null
                && IsScrap(item)
                && !item.isHeld
                && !item.isHeldByEnemy
                && !item.isPocketed
                && !item.deactivated
                && item.grabbable
                && !item.isInShipRoom
                && item.transform.position.y < Underground
                && (_withApparatus || !(item is LungProp lung && lung.isLungDocked));
        }

        /// <summary>A key is scrap to the game, but it is carried to be used.</summary>
        private static bool IsScrap(GrabbableObject item)
        {
            return item.itemProperties.isScrap && !(item is KeyItem);
        }

        /// <summary>Scrap on its way to the ship.</summary>
        private bool IsLoad(GrabbableObject item)
        {
            return IsScrap(item) && !_kit.Has(item.GetInstanceID());
        }

        private static Thing Seen(GrabbableObject item)
        {
            var kind = item.itemProperties;
            var piece = new Piece(kind.itemName, item.scrapValue, Mathf.Max(0, kind.weight - 1), kind.twoHanded);
            return new Thing(item.GetInstanceID(), Of(item.transform.position), piece);
        }
    }
}
