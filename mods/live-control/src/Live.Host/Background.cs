using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace Live.Host
{
    /// <summary>
    /// Keeps the bot's game silent, below every other window and without the keyboard, while somebody else uses the
    /// machine. Windows lets only the program in front hand the keyboard on, so this can't be done from outside.
    /// </summary>
    internal static class Background
    {
        /// <summary>The window that was in front when start-bot-game.ps1 started the game. Not set when a person plays it.</summary>
        private const string Setting = "LC_WINDOW_IN_FRONT";

        private const int BeforeWindowChanges = 5;
        private const int Activate = 5;
        private const int TakeKeyboard = 9;

        // Below all others; size, place and keyboard stay as they are. Without waiting for the game's thread, which can be loading.
        private static readonly IntPtr Bottom = new IntPtr(1);
        private const uint OnlyTheOrder = 0x4013;

        private static IntPtr _front;

        // Kept, as Windows calls it for as long as the game runs.
        private static readonly WindowChange Asked = Refuse;

        public static bool On { get; private set; }

        /// <summary>How often one of the game's windows was kept from coming to the front.</summary>
        public static int Refused { get; private set; }

        /// <summary>How often the keyboard went back to the window that had it.</summary>
        public static int GaveBack { get; private set; }

        /// <summary>Called on the game's own thread, which its windows belong to.</summary>
        public static void Start()
        {
            var front = Environment.GetEnvironmentVariable(Setting);
            if (string.IsNullOrEmpty(front))
            {
                return;
            }
            _front = new IntPtr(long.Parse(front, CultureInfo.InvariantCulture));
            On = true;
            Mute();
            if (SetWindowsHookExW(BeforeWindowChanges, Asked, IntPtr.Zero, GetCurrentThreadId()) == IntPtr.Zero)
            {
                throw new InvalidOperationException($"Windows doesn't let the game's window be kept behind the others (error {Marshal.GetLastWin32Error()})");
            }
            // On a thread of its own, as the game's stands still while it loads.
            new Thread(Keep) { IsBackground = true, Name = "Background" }.Start();
        }

        /// <summary>Every frame, as the game sets its volume itself.</summary>
        public static void Mute()
        {
            if (On)
            {
                AudioListener.volume = 0;
            }
        }

        // Windows asks before it activates a window or gives it the keyboard; anything but 0 says no.
        private static IntPtr Refuse(int change, IntPtr window, IntPtr more)
        {
            if (change == Activate || (change == TakeKeyboard && window != IntPtr.Zero))
            {
                Refused++;
                return new IntPtr(1);
            }
            return CallNextHookEx(IntPtr.Zero, change, window, more);
        }

        private static void Keep()
        {
            var own = GetCurrentProcessId();
            var refused = 0;
            while (true)
            {
                var front = GetForegroundWindow();
                GetWindowThreadProcessId(front, out var owner);
                // A refusal can leave the keyboard with no window at all.
                if (owner == own || (front == IntPtr.Zero && Refused != refused))
                {
                    // The desktop, where the window that had the keyboard is gone.
                    if (SetForegroundWindow(IsWindowVisible(_front) && !IsIconic(_front) ? _front : GetShellWindow()))
                    {
                        GaveBack++;
                    }
                    if (front != IntPtr.Zero)
                    {
                        SetWindowPos(front, Bottom, 0, 0, 0, 0, OnlyTheOrder);
                    }
                }
                else if (front != IntPtr.Zero)
                {
                    _front = front;
                    refused = Refused;
                }
                Thread.Sleep(10);
            }
        }

        [DllImport("kernel32")]
        private static extern uint GetCurrentProcessId();

        [DllImport("kernel32")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("user32")]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32")]
        private static extern bool IsIconic(IntPtr window);

        private delegate IntPtr WindowChange(int change, IntPtr window, IntPtr more);

        [DllImport("user32", SetLastError = true)]
        private static extern IntPtr SetWindowsHookExW(int kind, WindowChange asked, IntPtr module, uint thread);

        [DllImport("user32")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int change, IntPtr window, IntPtr more);

        [DllImport("user32")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
