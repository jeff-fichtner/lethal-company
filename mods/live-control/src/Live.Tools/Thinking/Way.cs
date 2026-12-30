#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Live.Tools.Thinking
{
    /// <summary>A place to keep away from: a circle on the floor, on one storey.</summary>
    public readonly struct Danger
    {
        public Danger(string name, Vector3 center, float radius, float weight = 1f, bool walks = false, Func<Vector3, bool>? covers = null)
        {
            Walks = walks;
            Covers = covers;
            Name = name;
            Center = center;
            Radius = radius;
            Weight = weight;
        }

        public string Name { get; }

        public Vector3 Center { get; }

        public float Radius { get; }

        /// <summary>For what shoots: the places in its line of fire. All of them are as bad as the next.</summary>
        public Func<Vector3, bool>? Covers { get; }

        /// <summary>It comes over the ground: walls and floors between keep it off.</summary>
        public bool Walks { get; }

        /// <summary>How bad a metre inside it is, next to a metre walked elsewhere.</summary>
        public float Weight { get; }
    }

    /// <summary>Measures ways: lists of corners joined by straight lines.</summary>
    public static class Way
    {
        private const float Storey = 3.5f;

        public static float Length(IReadOnlyList<Vector3> corners)
        {
            var length = 0f;
            for (var i = 1; i < corners.Count; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }
            return length;
        }

        /// <summary>How many metres of the way run through dangers, each metre times that danger's weight.</summary>
        public static float Exposure(IReadOnlyList<Vector3> corners, IReadOnlyList<Danger> dangers)
        {
            var exposure = 0f;
            for (var i = 1; i < corners.Count; i++)
            {
                foreach (var danger in dangers)
                {
                    exposure += danger.Weight * MetresInside(corners[i - 1], corners[i], danger);
                }
            }
            return exposure;
        }

        /// <summary>The danger the way runs into first, or null when it meets none.</summary>
        public static Danger? FirstMet(IReadOnlyList<Vector3> corners, IReadOnlyList<Danger> dangers)
        {
            for (var i = 1; i < corners.Count; i++)
            {
                foreach (var danger in dangers)
                {
                    if (MetresInside(corners[i - 1], corners[i], danger) > 0)
                    {
                        return danger;
                    }
                }
            }
            return null;
        }

        private static float MetresInside(Vector3 from, Vector3 to, Danger danger)
        {
            var way = to - from;
            var flat = new Vector2(way.X, way.Z);
            var start = new Vector2(from.X - danger.Center.X, from.Z - danger.Center.Z);
            var squared = flat.LengthSquared();
            float enter, leave;
            if (squared < 1e-6f)
            {
                return 0;
            }
            // Where the line enters and leaves the circle, as parts of its length.
            var middle = -Vector2.Dot(start, flat) / squared;
            var closest = (start + (flat * middle)).LengthSquared();
            var radius = danger.Radius * danger.Radius;
            if (closest >= radius)
            {
                return 0;
            }
            var half = (float)Math.Sqrt((radius - closest) / squared);
            enter = Math.Max(0, middle - half);
            leave = Math.Min(1, middle + half);
            if (leave <= enter)
            {
                return 0;
            }
            var height = from.Y + (way.Y * (enter + leave) / 2);
            return Math.Abs(height - danger.Center.Y) > Storey ? 0 : (leave - enter) * way.Length();
        }
    }
}
