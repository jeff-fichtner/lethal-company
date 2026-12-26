using System.Collections.Generic;
using System.Linq;

namespace Route.Guide.Thinking
{
    /// <summary>
    /// What the player took along from the ship, a shotgun or a stop sign to hit with: scrap to the game, but no load
    /// to bring home. It is kit until it leaves the hands.
    /// </summary>
    public sealed class Kit
    {
        private readonly HashSet<int> _kit = new HashSet<int>();
        private readonly HashSet<int> _load = new HashSet<int>();
        private bool _aboard;

        /// <summary>To be told often enough to see the player step out of the ship.</summary>
        public void Look(bool aboard, IReadOnlyCollection<int> carried)
        {
            _kit.IntersectWith(carried);
            _load.IntersectWith(carried);
            if (_aboard && !aboard)
            {
                _kit.UnionWith(carried.Except(_load));
            }
            if (!aboard)
            {
                _load.UnionWith(carried.Except(_kit));
            }
            _aboard = aboard;
        }

        public bool Has(int id)
        {
            return _kit.Contains(id);
        }

        public void Forget()
        {
            _kit.Clear();
            _load.Clear();
            _aboard = false;
        }
    }
}
