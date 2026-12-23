#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Live.Tools.Thinking
{
    /// <summary>An item the bot could fetch next, with the walking it costs.</summary>
    public readonly struct Find
    {
        public Find(int value, float there, float back, bool twoHanded = false)
        {
            Value = value;
            There = there;
            Back = back;
            TwoHanded = twoHanded;
        }

        public int Value { get; }

        /// <summary>Metres from where the bot stands to the item.</summary>
        public float There { get; }

        /// <summary>Metres from the item to the way out.</summary>
        public float Back { get; }

        /// <summary>Fills both hands: nothing can be picked up after it.</summary>
        public bool TwoHanded { get; }
    }

    public static class Choices
    {
        private const float PickUpMetres = 6f;

        /// <summary>
        /// The find that brings the most value for each extra metre walked, or -1 when none is worth it. An extra
        /// metre is one beyond going straight out now.
        /// </summary>
        public static int NextFind(IReadOnlyList<Find> finds, float outNow, float metresLeft, int freeSlots)
        {
            var best = -1;
            var bestRate = 0f;
            for (var i = 0; i < finds.Count; i++)
            {
                var find = finds[i];
                if (freeSlots < 1 || find.There + find.Back > metresLeft)
                {
                    continue;
                }
                var extra = Math.Max(0, find.There + find.Back - outNow) + PickUpMetres;
                // A two-handed item ends the trip, so it has to be worth the slots it leaves empty.
                var cost = find.TwoHanded && freeSlots > 1 ? extra + (20f * (freeSlots - 1)) : extra;
                var rate = find.Value / cost;
                if (rate > bestRate)
                {
                    best = i;
                    bestRate = rate;
                }
            }
            return best;
        }

        /// <summary>
        /// Which items to sell so that they fetch at least the amount wanted with the least to spare. All of them when
        /// even that falls short.
        /// </summary>
        public static List<int> ToSell(IReadOnlyList<int> values, int wanted)
        {
            var total = values.Sum();
            if (total <= wanted)
            {
                return Enumerable.Range(0, values.Count).ToList();
            }
            // For every sum up to the total: the item added last to reach it, and the sum before it.
            var last = new int[total + 1];
            for (var sum = 1; sum <= total; sum++)
            {
                last[sum] = -1;
            }
            last[0] = values.Count;
            for (var i = 0; i < values.Count; i++)
            {
                for (var sum = total; sum >= values[i]; sum--)
                {
                    if (values[i] > 0 && last[sum] == -1 && last[sum - values[i]] != -1 && last[sum - values[i]] != i)
                    {
                        last[sum] = i;
                    }
                }
            }
            var reached = Math.Max(0, wanted);
            while (last[reached] == -1)
            {
                reached++;
            }
            var chosen = new List<int>();
            while (reached > 0)
            {
                chosen.Add(last[reached]);
                reached -= values[last[reached]];
            }
            chosen.Reverse();
            return chosen;
        }
    }
}
