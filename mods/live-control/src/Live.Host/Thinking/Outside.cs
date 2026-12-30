using System;

namespace Live.Host.Thinking
{
    /// <summary>Which addresses leave this machine.</summary>
    internal static class Outside
    {
        /// <summary>A file on another machine's share does, too: it goes over the network.</summary>
        public static bool Is(Uri place)
        {
            return place.IsFile ? place.IsUnc : !place.IsLoopback;
        }
    }
}
