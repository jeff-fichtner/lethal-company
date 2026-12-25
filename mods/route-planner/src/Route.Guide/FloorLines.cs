using System.Collections.Generic;
using System.Linq;
using Route.Guide.Thinking;
using UnityEngine;
using UnityEngine.Rendering;

namespace Route.Guide
{
    /// <summary>
    /// Draws the course on the floor: wide and green to the next stop, thin and yellow to the scrap after it, thin
    /// and blue on the way home. Only this machine sees it.
    /// </summary>
    internal sealed class FloorLines
    {
        private const float Step = 1f;
        private const float InFrontOfFeet = 1f;
        private const float RightOfTheWay = 0.2f;

        // Above the floor by more than half the width, or a line turned to the eye sinks into it.
        private const float AboveFloor = 0.12f;
        private const float NextWidth = 0.16f;
        private const float LaterWidth = 0.07f;

        private static readonly Color Next = new Color(0.1f, 0.9f, 0.3f);
        private static readonly Color Later = new Color(0.9f, 0.7f, 0.1f);
        private static readonly Color Home = new Color(0.2f, 0.5f, 1f);

        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private readonly List<Walk?> _drawn = new List<Walk?>();
        private GameObject? _holder;
        private Shader? _shader;

        public void Show(Course course)
        {
            var legs = course.Legs;
            var home = legs.TakeWhile(l => l.To != Stop.WayOut && l.To != Stop.Ship).Count();
            for (var i = 0; i < legs.Count; i++)
            {
                var line = Line(i);
                // The way to the next stop starts at the player, so it is new each time; the others only when they changed.
                if (i == 0 || !Same(_drawn[i], legs[i].Walk))
                {
                    var points = Points(legs[i].Walk, first: i == 0);
                    line.positionCount = points.Length;
                    line.SetPositions(points);
                    _drawn[i] = legs[i].Walk;
                }
                line.widthMultiplier = i == 0 ? NextWidth : LaterWidth;
                line.material.color = i == 0 ? Next : i >= home ? Home : Later;
                line.enabled = true;
            }
            for (var i = legs.Count; i < _lines.Count; i++)
            {
                _lines[i].enabled = false;
            }
        }

        public void Hide()
        {
            foreach (var line in _lines.Where(l => l != null))
            {
                line.enabled = false;
            }
        }

        public void Clear()
        {
            foreach (var line in _lines.Where(l => l != null))
            {
                Object.Destroy(line.material);
            }
            if (_holder != null)
            {
                Object.Destroy(_holder);
            }
            _lines.Clear();
            _drawn.Clear();
        }

        private static bool Same(Walk? drawn, Walk walk)
        {
            return drawn != null && drawn.Corners.SequenceEqual(walk.Corners);
        }

        private static Vector3[] Points(Walk walk, bool first)
        {
            var way = first ? Ribbon.Ahead(walk.Corners, InFrontOfFeet) : walk.Corners;
            return Ribbon
                .InSteps(Ribbon.ToTheRight(way, RightOfTheWay), Step)
                .Select(p => OnFloor(Eyes.Of(p)))
                .ToArray();
        }

        /// <summary>The walkable map runs straight between its corners; the floor under it doesn't.</summary>
        private static Vector3 OnFloor(Vector3 place)
        {
            var mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            var floor = Physics.Raycast(place + (Vector3.up * 0.8f), Vector3.down, out var hit, 2.5f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point
                : place;
            return floor + (Vector3.up * AboveFloor);
        }

        private LineRenderer Line(int number)
        {
            if (_holder == null)
            {
                _lines.Clear();
                _drawn.Clear();
                _holder = new GameObject("Route");
                Object.DontDestroyOnLoad(_holder);
            }
            while (_lines.Count <= number)
            {
                var line = new GameObject($"Leg {_lines.Count + 1}").AddComponent<LineRenderer>();
                line.transform.SetParent(_holder.transform);
                line.useWorldSpace = true;
                line.numCornerVertices = 2;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.material = new Material(Unlit());
                _lines.Add(line);
                _drawn.Add(null);
            }
            return _lines[number];
        }

        /// <summary>The game's own shader for things that shine by themselves, so the line shows in the dark.</summary>
        private Shader Unlit()
        {
            _shader ??= Shader.Find("HDRP/Unlit");
            return _shader != null ? _shader : throw new System.InvalidOperationException("The game has no HDRP/Unlit shader any more");
        }
    }
}
