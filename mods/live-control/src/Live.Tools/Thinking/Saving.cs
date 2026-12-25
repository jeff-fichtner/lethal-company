#nullable enable
namespace Live.Tools.Thinking
{
    /// <summary>When the game's own save writes the run, and why it doesn't at other times.</summary>
    public static class Saving
    {
        /// <summary>Whether a line of the game's log tells that a save broke off, or that an item's detail was not written.</summary>
        public static bool IsFailure(string line)
        {
            return line.StartsWith("Error while trying to save", System.StringComparison.Ordinal)
                || line.StartsWith("An error occured while getting item data to save", System.StringComparison.Ordinal);
        }

        /// <summary>Why saving now would write nothing of the run, or null when it writes it.</summary>
        public static string? Refusal(bool hosts, bool challenge, bool inOrbit, bool loadingMoon)
        {
            if (!hosts)
            {
                return "Only the host's game saves the run";
            }
            if (challenge)
            {
                return "The weekly challenge has no run to save: the game keeps its result only";
            }
            if (!inOrbit)
            {
                return "The game saves the run in orbit only; on a moon it would only count this visit as one that was quit";
            }
            return loadingMoon ? "The game is loading a moon, and saves nothing until the ship is back in orbit" : null;
        }
    }
}
