using System;
using System.Threading;
using HarmonyLib;
using Live.Host.Thinking;
using UnityEngine.Networking;

namespace Live.Host
{
    /// <summary>
    /// Refuses every web request to another machine. Unity's own services and the mods all send theirs through one
    /// method. Steam and Discord are closed before the start: their libraries aren't in the copy the bot plays.
    /// </summary>
    internal static class NothingOut
    {
        private static int _refused;

        public static int Refused => _refused;

        public static void Close()
        {
            var harmony = new Harmony("live.control.nothing-out");
            var send = AccessTools.Method(typeof(UnityWebRequest), nameof(UnityWebRequest.SendWebRequest))
                ?? throw new MissingMethodException(nameof(UnityWebRequest), nameof(UnityWebRequest.SendWebRequest));
            harmony.Patch(send, prefix: new HarmonyMethod(typeof(NothingOut), nameof(OnlyHere)));

            using var probe = UnityWebRequest.Get("https://example.invalid/");
            try
            {
                probe.SendWebRequest();
            }
            catch (InvalidOperationException)
            {
                _refused = 0;
                return;
            }
            throw new InvalidOperationException("Web requests are not refused");
        }

        private static void OnlyHere(UnityWebRequest __instance)
        {
            var place = __instance.uri;
            if (!Outside.Is(place))
            {
                return;
            }
            Interlocked.Increment(ref _refused);
            throw new InvalidOperationException($"The bot's game sends nothing out: {place.Host}");
        }
    }
}
