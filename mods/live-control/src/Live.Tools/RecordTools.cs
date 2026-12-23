using System;
using System.IO;
using System.Linq;
using System.Reflection;
using GameNetcodeStuff;
using Live.Protocol;
using Live.Tools.Thinking;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Live.Tools
{
    /// <summary>Writes down the ways a person walks, for the bot to follow.</summary>
    public static class RecordTools
    {
        private const string FolderSetting = "LC_TRAILS";

        private static readonly FieldInfo IsJumping = typeof(PlayerControllerB).GetField("isJumping", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ToolException("The game has no isJumping any more");

        private static Recording? _recording;
        private static JObject? _landing;
        private static string? _file;
        private static string? _folder;

        [LiveTool("record", "Switches recording the player's ways on or off. While on, every landing gets a file in the trails folder, with a leg for each way from the ship or an entrance to the next one.")]
        public static object Record(bool on = true)
        {
            if (on)
            {
                var folder = Environment.GetEnvironmentVariable(FolderSetting);
                if (string.IsNullOrWhiteSpace(folder))
                {
                    throw new ToolException($"{FolderSetting} is not set: it is the folder the ways are written to. start-bot-game.ps1 sets it.");
                }
                _folder = folder;
                _ = Controls.Body;
            }
            else
            {
                Finish("stopped");
                _folder = null;
            }
            return Recorded();
        }

        [LiveTool("recorded", "Whether recording is on, and the legs recorded on this landing.")]
        public static object Recorded()
        {
            return new
            {
                on = _folder != null,
                file = _file,
                legs = _recording?.Legs.Select(l => new
                {
                    l.Area,
                    l.From,
                    l.To,
                    seconds = l.Moments[l.Moments.Count - 1].Time - l.Moments[0].Time,
                    moments = l.Moments.Count,
                    jumps = l.Moments.Count(m => m.Gait == Gait.Jump),
                    ladders = l.Moments.Any(m => m.Gait == Gait.Ladder),
                }),
            };
        }

        [LiveTool("where", "The room of the maze the player is in: its kind, its place and turn, and the player's place seen from the room.")]
        public static object Where()
        {
            if (!Here.Me.isInsideFactory)
            {
                return new { area = Area(), at = StateTools.Round(Here.Feet) };
            }
            var room = Rooms.At(Here.Feet) ?? throw new ToolException("There is no maze");
            return new
            {
                area = Area(),
                at = StateTools.Round(Here.Feet),
                room = Rooms.Kind(room),
                number = Rooms.Number(room),
                of = Rooms.All.Count,
                spot = StateTools.Round(room.transform.InverseTransformPoint(Here.Feet)),
                roomAt = StateTools.Round(room.transform.position),
                turned = room.transform.eulerAngles.y,
            };
        }

        [LiveUnload]
        public static void Unload()
        {
            Finish("stopped");
        }

        /// <summary>Once a frame, while recording is on.</summary>
        internal static void Tick()
        {
            if (_folder == null || StartOfRound.Instance == null || GameNetworkManager.Instance == null || GameNetworkManager.Instance.localPlayerController == null)
            {
                return;
            }
            if (!Here.Landed)
            {
                Finish("the ship left");
                return;
            }
            if (!Here.Alive)
            {
                Finish("died");
                return;
            }
            if (_recording == null)
            {
                Begin(_folder);
            }
            if (_recording!.Add(Now(), NearestDoor))
            {
                Write();
            }
        }

        private static void Begin(string folder)
        {
            var moon = Here.Round.currentLevel.PlanetName.Replace(" ", "");
            _recording = new Recording();
            _landing = new JObject
            {
                ["moon"] = moon,
                ["weather"] = Here.Round.currentLevel.currentWeather.ToString(),
                ["seed"] = Here.Round.randomMapSeed,
                ["maze"] = RoundManager.Instance.currentDungeonType,
            };
            _file = Path.Combine(folder, moon, $"{DateTime.Now:yyyyMMdd-HHmmss}.json");
            HUDManager.Instance.DisplayTip("Recording", "Your way is recorded until the ship leaves.");
        }

        private static void Finish(string why)
        {
            if (_recording == null)
            {
                return;
            }
            if (_recording.End(why))
            {
                Write();
            }
            _recording = null;
        }

        private static void Write()
        {
            _landing!["legs"] = new JArray(_recording!.Legs.Where(l => l.To != null).Select(l => new JObject
            {
                ["area"] = l.Area,
                ["from"] = l.From,
                ["to"] = l.To,
                ["moments"] = new JArray(l.Moments.Select(Json)),
            }));
            Directory.CreateDirectory(Path.GetDirectoryName(_file!)!);
            File.WriteAllText(_file!, _landing.ToString(Formatting.None));
        }

        private static JObject Json(Moment moment)
        {
            var json = new JObject
            {
                ["t"] = Math.Round(moment.Time, 2),
                ["at"] = Place(moment.At),
                ["gait"] = moment.Gait.ToString().ToLowerInvariant(),
            };
            if (moment.Room != null)
            {
                json["room"] = moment.Room;
                json["number"] = moment.RoomNumber;
                json["spot"] = Place(moment.Spot);
            }
            return json;
        }

        private static JArray Place(System.Numerics.Vector3 v)
        {
            return new JArray(Math.Round(v.X, 2), Math.Round(v.Y, 2), Math.Round(v.Z, 2));
        }

        private static Moment Now()
        {
            var me = Here.Me;
            var at = Here.Feet;
            var room = me.isInsideFactory ? Rooms.At(at) : null;
            return room == null
                ? new Moment(Time.time, Area(), Threats.Numbers(at), GaitOf(me))
                : new Moment(Time.time, Area(), Threats.Numbers(at), GaitOf(me), Rooms.Kind(room), Rooms.Number(room), Threats.Numbers(room.transform.InverseTransformPoint(at)));
        }

        private static string Area()
        {
            return Here.Me.isInsideFactory ? "inside" : Here.OnShip ? Recording.Ship : "outside";
        }

        private static Gait GaitOf(PlayerControllerB me)
        {
            if (me.isClimbingLadder)
            {
                return Gait.Ladder;
            }
            if ((bool)IsJumping.GetValue(me))
            {
                return Gait.Jump;
            }
            if (!me.thisController.isGrounded && me.isFallingNoJump)
            {
                return Gait.Fall;
            }
            return me.isCrouching ? Gait.Crouch : me.isSprinting ? Gait.Run : Gait.Walk;
        }

        private static string NearestDoor()
        {
            var door = Object
                .FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None)
                .OrderBy(e => Vector3.Distance(e.entrancePoint.position, Here.Feet))
                .FirstOrDefault() ?? throw new ToolException("This moon has no entrances");
            return $"entrance {door.entranceId}";
        }
    }
}
