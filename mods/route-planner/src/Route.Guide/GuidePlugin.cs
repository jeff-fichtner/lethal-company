using System;
using System.Diagnostics;
using System.Linq;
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
        private const float LooksEvery = 0.25f;
        private const float MeasuresFor = 3f;

        private readonly FloorLines _lines = new FloorLines();
        private ConfigEntry<bool>? _shown;
        private ConfigEntry<Key>? _key;
        private ConfigEntry<float>? _backBy;
        private Eyes? _eyes;
        private Thinking.Guide? _guide;
        private GUIStyle? _text;
        private float _next;
        private string _told = "";

        /// <summary>The course shown now, for live control to read; null while there is none.</summary>
        public static Course? Course { get; private set; }

        /// <summary>What the panel says now; null while it is not shown.</summary>
        public static Words? Words { get; private set; }

        private void Awake()
        {
            _shown = Config.Bind("Guide", "Shown", true, "The line on the floor and the panel. The key below switches it too");
            _key = Config.Bind("Guide", "Key", Key.K, "Shows and hides the guide");
            _backBy = Config.Bind("Guide", "Back at the ship by", 18.5f, new ConfigDescription("The hour, in the game's time, by which the last load is to be aboard: 18.5 is half past six in the evening", new AcceptableValueRange<float>(8f, 23.5f)));
            var slots = Config.Bind("Guide", "Slots for scrap", 4, new ConfigDescription("How many item slots take scrap. The game gives 4; the ones reserved-slot mods add for tools come after these", new AcceptableValueRange<int>(1, 20)));
            var apparatus = Config.Bind("Guide", "Fetches the Apparatus", false, "Taking it turns off the facility's lights and can bring monsters");
            var pace = new Pace
            {
                MetresPerSecond = Config.Bind("Pace", "Metres per second", 3.5f, new ConfigDescription("How fast you get along with empty hands, rests and looking around included", new AcceptableValueRange<float>(0.5f, 20f))).Value,
                SecondsPerPiece = Config.Bind("Pace", "Seconds per piece", 2f, new ConfigDescription("Picking a piece up", new AcceptableValueRange<float>(0f, 120f))).Value,
                SecondsPerDoor = Config.Bind("Pace", "Seconds per door", 4f, new ConfigDescription("Going in or out of the facility", new AcceptableValueRange<float>(0f, 120f))).Value,
                SecondsAtShip = Config.Bind("Pace", "Seconds at the ship", 15f, new ConfigDescription("Putting a load down and setting out again", new AcceptableValueRange<float>(0f, 600f))).Value,
            };
            _eyes = new Eyes(slots.Value, apparatus.Value);
            _guide = new Thinking.Guide(new Ground(), pace);
            Logger.LogInfo(_shown.Value ? $"Shown; {_key.Value} hides it" : $"Hidden; {_key.Value} shows it");
        }

        private void Update()
        {
            if (!Eyes.OnTheJob)
            {
                if (Course != null || _told != "")
                {
                    Hide();
                    _eyes!.Forget();
                    _guide!.Forget();
                    _told = "";
                }
                return;
            }
            Switch();
            if (!_shown!.Value || Time.realtimeSinceStartup < _next)
            {
                return;
            }
            _next = Time.realtimeSinceStartup + LooksEvery;
            var level = _eyes!.Level();
            var scene = _eyes.Scene(_backBy!.Value);
            var watch = Stopwatch.StartNew();
            if (!_guide!.Measure(scene, level, () => watch.Elapsed.TotalMilliseconds < MeasuresFor))
            {
                // The rest of the facility in the next frames; the course so far stands.
                _next = 0;
                return;
            }
            var course = _guide.Update(scene, level);
            if (course == null)
            {
                Hide();
                return;
            }
            Course = course;
            Words = Words.For(course, scene, DayClock.Told(_backBy.Value), _eyes.ToQuota());
            _lines.Show(course);
            Tell(course, scene, watch);
        }

        private void OnGUI()
        {
            var me = Eyes.Me;
            if (Words == null || me == null || me.inTerminalMenu || me.quickMenuManager.isMenuOpen)
            {
                return;
            }
            _text ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 60), wordWrap = false, richText = false };
            var line = _text.fontSize * 1.5f;
            var box = new Rect(Screen.width * 0.02f, Screen.height * 0.3f, Screen.width * 0.42f, (line * 3) + 12);
            GUI.Box(box, GUIContent.none);
            Write(box, 0, line, Words.Now, new Color(0.4f, 1f, 0.5f));
            Write(box, 1, line, Words.Next, Color.white);
            Write(box, 2, line, Words.Why, new Color(0.8f, 0.8f, 0.8f));
        }

        private void OnDestroy()
        {
            Hide();
            _lines.Clear();
        }

        private void Write(Rect box, int row, float line, string text, Color color)
        {
            _text!.normal.textColor = color;
            GUI.Label(new Rect(box.x + 8, box.y + 6 + (row * line), box.width - 16, line), text, _text);
        }

        private void Switch()
        {
            var me = Eyes.Me!;
            var keyboard = Keyboard.current;
            if (_key!.Value == Key.None || keyboard == null || me.isTypingChat || me.inTerminalMenu || me.quickMenuManager.isMenuOpen || !keyboard[_key.Value].wasPressedThisFrame)
            {
                return;
            }
            _shown!.Value = !_shown.Value;
            if (!_shown.Value)
            {
                Hide();
            }
        }

        private void Hide()
        {
            Course = null;
            Words = null;
            _lines.Hide();
        }

        private void Tell(Course course, Scene scene, Stopwatch watch)
        {
            var told = $"{course.Errand.Door?.Number}: {string.Join(", ", course.Errand.Things.Select(t => t.Id))}, {course.Legs.Count == 0}";
            if (told == _told)
            {
                return;
            }
            _told = told;
            Logger.LogInfo($"{Words!.Now}. {Words.Next}. {course.Errand.Value} more today; {course.Seconds:0} of {scene.SecondsLeft:0} s, from {scene.Things.Count} pieces ({watch.ElapsedMilliseconds} ms)");
        }
    }
}
