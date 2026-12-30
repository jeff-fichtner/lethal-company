using System;
using System.Collections.Generic;
using System.Linq;

namespace Live.Tools.Thinking
{
    /// <summary>What to sell: as little as brings the money wanted.</summary>
    public static class Selling
    {
        /// <param name="worth">What each piece aboard is worth.</param>
        /// <param name="rate">The part of it the Company pays today.</param>
        /// <param name="wanted">The credits to bring in.</param>
        /// <returns>The places of the pieces to sell; all of them when they don't bring enough.</returns>
        public static List<int> Choose(IReadOnlyList<int> worth, float rate, int wanted)
        {
            var need = (int)MathF.Ceiling(wanted / rate) + 1;
            var all = Enumerable.Range(0, worth.Count).ToList();
            if (wanted <= 0)
            {
                return new List<int>();
            }
            var sum = worth.Sum();
            if (sum <= need)
            {
                return all;
            }
            // Leaving out the most one can: a sum of what stays, as near under the surplus as it gets.
            var spare = sum - need;
            var with = new int[spare + 1];
            for (var s = 1; s <= spare; s++)
            {
                with[s] = -1;
            }
            var last = new Dictionary<(int piece, int sum), bool>();
            for (var i = 0; i < worth.Count; i++)
            {
                for (var s = spare; s >= worth[i] && worth[i] > 0; s--)
                {
                    if (with[s] < 0 && with[s - worth[i]] >= 0)
                    {
                        with[s] = i + 1;
                        last[(i, s)] = true;
                    }
                }
            }
            var best = spare;
            while (with[best] < 0)
            {
                best--;
            }
            var stays = new HashSet<int>();
            for (var i = worth.Count - 1; i >= 0; i--)
            {
                if (last.ContainsKey((i, best)))
                {
                    stays.Add(i);
                    best -= worth[i];
                }
            }
            return all.Where(i => !stays.Contains(i)).ToList();
        }
    }
}
