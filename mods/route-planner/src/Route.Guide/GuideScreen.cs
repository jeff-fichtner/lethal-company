using System.Diagnostics;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using Route.Guide.Thinking;
using Route.Planner.Thinking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Route.Guide
{
    /// <summary>
    /// Follows the player and shows the course. It has an object of its own: the game removes the mod loader's at its
    /// first scene, with the plugins on it, unless the loader is set to hide it.
    /// </summary>
    internal sealed class GuideScreen : MonoBehaviour
    {
        private const float LooksEvery = 0.25f;
        private const float MeasuresFor = 3f;

        private readonly FloorLines _lines = new FloorLines();
        private ManualLogSource? _log;
        private ConfigEntry<bool>? _shown;
        private ConfigEntry<Key>? _key;
        private ConfigEntry<float>? _backBy;
        private Eyes? _eyes;
        private Thinking.Guide? _guide;
        private GUIStyle? _text;
        private float _next;
        private string _told = "";

        public static Course? Course { get; private set; }

        public static Words? Words { get; private set; }

        public static void Open(ManualLogSource log, ConfigEntry<bool> shown, ConfigEntry<Key> key, ConfigEntry<float> backBy, Eyes eyes, Thinking.Guide guide)
        {
            var holder = new GameObject("Route guide") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(holder);
            var screen = holder.AddComponent<GuideScreen>();
            screen._log = log;
            screen._shown = shown;
            screen._key = key;
            screen._backBy = backBy;
            screen._eyes = eyes;
            screen._guide = guide;
        }

        private void Update()
        {
            _eyes!.Watch();
            if (!Eyes.OnTheJob)
            {
                if (Course != null || _told != "")
                {
                    Hide();
                    _eyes.Forget();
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
            var level = _eyes.Level();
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
            var widest = new[] { Words.Now, Words.Next, Words.Why }.Max(row => _text.CalcSize(new GUIContent(row)).x);
            // Under the game's body figure and above its chat.
            var box = new Rect(Screen.width * 0.02f, Screen.height * 0.38f, Mathf.Min(widest + 20, Screen.width * 0.7f), (line * 3) + 12);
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
            _log!.LogInfo($"{Words!.Now}. {Words.Next}. {course.Errand.Value} more today; {course.Seconds:0} of {scene.SecondsLeft:0} s, from {scene.Things.Count} pieces ({watch.ElapsedMilliseconds} ms)");
        }
    }
}
