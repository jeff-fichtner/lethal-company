using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using Live.Protocol;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Live.Tools
{
    /// <summary>
    /// The bot's hands: it holds and presses the keys of the game's own keyboard and mouse, so that speed, stamina,
    /// reach, weight and every rule of the game apply to it as to a person. Only looking is set directly, at the
    /// speed a hand turns a mouse.
    /// </summary>
    internal static class Controls
    {
        private const float TurnSpeed = 420f;
        private const int PressFrames = 4;

        // Seconds for the eyes to go twice from side to side and once behind.
        private const float AboutEvery = 6.4f;
        private const float Behind = 0.9f;
        private const float AsideMost = 70f;
        private const float FloorAhead = 10f;

        private static readonly FieldInfo CameraUp = typeof(PlayerControllerB).GetField("cameraUp", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ToolException("The game has no cameraUp any more");

        private static readonly Dictionary<Key, int> Pressed = new Dictionary<Key, int>();
        private static readonly HashSet<Key> Held = new HashSet<Key>();
        private static Vector3? _walk;
        private static Vector3? _look;
        private static int _about = -9;
        private static Body? _body;
        private static int _scroll;
        private static int _click;
        private static bool _button;
        private static int _scan;
        private static bool _sent;

        public static bool Sprint { get; set; }

        /// <summary>A newer build of the tools is in use.</summary>
        public static bool Replaced { get; private set; }

        public static bool Crouched => Here.Me.isCrouching;

        public static Body Body
        {
            get
            {
                if (_body == null)
                {
                    var holder = new GameObject("Bot");
                    Object.DontDestroyOnLoad(holder);
                    holder.hideFlags = HideFlags.HideAndDontSave;
                    _body = holder.AddComponent<Body>();
                }
                return _body;
            }
        }

        [LiveUnload]
        public static void Unload()
        {
            Replaced = true;
            if (_body != null)
            {
                Object.Destroy(_body.gameObject);
            }
            LetGo();
            Send();
        }

        /// <summary>Walks towards a place until told otherwise.</summary>
        public static void WalkTowards(Vector3 place)
        {
            _walk = place;
        }

        public static void Stand()
        {
            _walk = null;
            Sprint = false;
        }

        public static void LookAt(Vector3 place)
        {
            _look = place;
        }

        public static void LookAhead()
        {
            _look = null;
        }

        /// <summary>For this frame of a walk: the eyes go from side to side, and now and then behind, while the feet go on.</summary>
        public static void LookAbout()
        {
            _about = Time.frameCount;
        }

        /// <summary>Where the eyes are in their round, in degrees from straight ahead.</summary>
        private static float Aside()
        {
            var part = Time.time % AboutEvery;
            return part > AboutEvery - Behind ? 180f : Mathf.Sin(part / (AboutEvery - Behind) * Mathf.PI * 4) * AsideMost;
        }

        public static void Press(Key key)
        {
            Pressed[key] = PressFrames;
        }

        public static void Hold(Key key, bool down)
        {
            if (down)
            {
                Held.Add(key);
            }
            else
            {
                Held.Remove(key);
            }
        }

        /// <summary>Presses the right mouse button: the game's own scan.</summary>
        public static void Scan()
        {
            _scan = PressFrames;
        }

        /// <summary>Turns the mouse wheel one step, to the next item slot.</summary>
        public static void Scroll()
        {
            _scroll = 2;
        }

        public static void Click()
        {
            _click = PressFrames;
        }

        public static void HoldButton(bool down)
        {
            _button = down;
        }

        public static void LetGo()
        {
            Pressed.Clear();
            Held.Clear();
            _scroll = 0;
            _click = 0;
            _scan = 0;
            _button = false;
            _look = null;
            Stand();
        }

        /// <summary>How far the view is from pointing at a place, in degrees.</summary>
        public static float OffTarget(Vector3 place)
        {
            var camera = Here.Me.gameplayCamera.transform;
            return Vector3.Angle(camera.forward, place - camera.position);
        }

        private static readonly bool InBackground = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("LC_WINDOW_IN_FRONT"));

        /// <summary>Once a frame: turns, then sends the keys.</summary>
        internal static void Tick()
        {
            if (GameNetworkManager.Instance == null || GameNetworkManager.Instance.localPlayerController == null)
            {
                return;
            }
            // Only while the bot has something to do: otherwise the keyboard and mouse are the person's.
            var busy = _walk != null || _look != null || Held.Count > 0 || Pressed.Count > 0 || _scroll > 0 || _click > 0 || _scan > 0 || _button;
            if (busy || _sent)
            {
                InputSystem.settings.backgroundBehavior = busy
                    ? InputSettings.BackgroundBehavior.IgnoreFocus
                    : InputSettings.BackgroundBehavior.ResetAndDisableNonBackgroundDevices;
                Turn();
                Send();
            }
            _sent = busy;
            // The host keeps a game in the background silent.
            AudioListener.volume = Application.isFocused && !InBackground ? IngamePlayerSettings.Instance.settings.masterVolume : 0f;
        }

        private static void Turn()
        {
            var me = Here.Me;
            if (!Here.Alive || (me.inSpecialInteractAnimation && !me.isClimbingLadder) || me.inTerminalMenu || me.disableLookInput)
            {
                return;
            }
            var eye = me.gameplayCamera.transform.position;
            Vector3 towards;
            if (_look != null)
            {
                towards = _look.Value - eye;
            }
            else if (_walk != null)
            {
                towards = _walk.Value - me.transform.position;
                towards.y = 0;
                if (towards.sqrMagnitude < 0.01f)
                {
                    return;
                }
            }
            else
            {
                return;
            }
            var wanted = Quaternion.LookRotation(towards).eulerAngles;
            if (_look == null && Time.frameCount - _about <= 2)
            {
                wanted = new Vector3(FloorAhead, wanted.y + Aside(), 0);
            }
            var step = TurnSpeed * Time.deltaTime;
            var pitch = Mathf.Clamp(Mathf.DeltaAngle(0, wanted.x), -80f, 60f);
            CameraUp.SetValue(me, Mathf.MoveTowards((float)CameraUp.GetValue(me), pitch, step));
            if (me.isClimbingLadder)
            {
                return;
            }
            var body = me.thisPlayerBody;
            var yaw = Mathf.MoveTowardsAngle(body.eulerAngles.y, wanted.y, step);
            body.eulerAngles = new Vector3(body.eulerAngles.x, yaw, body.eulerAngles.z);
        }

        private static void Send()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null)
            {
                return;
            }
            // The engine switches both off while another window is in front.
            foreach (var device in new InputDevice[] { keyboard, mouse })
            {
                if (!device.enabled)
                {
                    InputSystem.EnableDevice(device);
                }
            }
            var keys = new HashSet<Key>(Held);
            foreach (var key in new List<Key>(Pressed.Keys))
            {
                keys.Add(key);
                if (--Pressed[key] <= 0)
                {
                    Pressed.Remove(key);
                }
            }
            if (_walk != null && GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null)
            {
                var me = GameNetworkManager.Instance.localPlayerController;
                var way = _walk.Value - me.transform.position;
                way.y = 0;
                if (way.sqrMagnitude > 0.0025f)
                {
                    var local = Quaternion.Inverse(Quaternion.Euler(0, me.thisPlayerBody.eulerAngles.y, 0)) * way.normalized;
                    Add(keys, local.z > 0.38f, Key.W);
                    Add(keys, local.z < -0.38f, Key.S);
                    Add(keys, local.x > 0.38f, Key.D);
                    Add(keys, local.x < -0.38f, Key.A);
                    Add(keys, Sprint, Key.LeftShift);
                }
            }
            var all = new Key[keys.Count];
            keys.CopyTo(all);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(all));

            var state = new MouseState { scroll = new Vector2(0, _scroll > 1 ? 120 : 0) };
            _scroll = Mathf.Max(0, _scroll - 1);
            if (_click > 0 || _button)
            {
                _click = Mathf.Max(0, _click - 1);
                state = state.WithButton(MouseButton.Left);
            }
            if (_scan > 0)
            {
                _scan--;
                state = state.WithButton(MouseButton.Right);
            }
            InputSystem.QueueStateEvent(mouse, state);
        }

        private static void Add(HashSet<Key> keys, bool wanted, Key key)
        {
            if (wanted)
            {
                keys.Add(key);
            }
        }
    }

    /// <summary>Gives the bot a place in the game's frames: its keys go out every frame, and its jobs run on it.</summary>
    internal sealed class Body : MonoBehaviour
    {
        private void Update()
        {
            Controls.Tick();
            RecordTools.Tick();
            EventTools.Tick();
            Fair.Eyes.Tick();
            Fair.Player.Tick();
        }
    }
}
