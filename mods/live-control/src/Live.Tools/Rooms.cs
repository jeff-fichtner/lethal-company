using System.Collections.Generic;
using System.Linq;
using DunGen;
using UnityEngine;

namespace Live.Tools
{
    /// <summary>The rooms today's maze is built from. The same kinds of room come back every day, joined differently.</summary>
    internal static class Rooms
    {
        public static IReadOnlyList<Tile> All
        {
            get
            {
                var round = RoundManager.Instance;
                var dungeon = round != null && round.dungeonGenerator != null ? round.dungeonGenerator.Generator.CurrentDungeon : null;
                return dungeon != null ? (IReadOnlyList<Tile>)dungeon.AllTiles : new Tile[0];
            }
        }

        public static string Kind(Tile room)
        {
            return room.name.Replace("(Clone)", "").Trim();
        }

        /// <summary>The room a place is in: the one whose floor is below it, or else the nearest by its outline.</summary>
        public static Tile? At(Vector3 place)
        {
            if (Physics.Raycast(place + (Vector3.up * 0.5f), Vector3.down, out var floor, 4f, Here.Round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                var below = floor.collider.GetComponentInParent<Tile>();
                if (below != null)
                {
                    return below;
                }
            }
            return All
                .Where(t => t != null)
                .OrderBy(t => t.Bounds.SqrDistance(place))
                .FirstOrDefault();
        }

        public static int Number(Tile room)
        {
            var all = All;
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] == room)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
