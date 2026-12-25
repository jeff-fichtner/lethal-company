using System;

namespace Route.Guide.Thinking
{
    /// <summary>The game's clock: the day starts at 6 in the morning, and how far it has come is told as a part of it.</summary>
    public static class DayClock
    {
        private const int Start = 6 * 60;

        public static float SecondsUntil(float hour, float dayPart, int hoursInDay, float secondsInDay, float speed)
        {
            var part = ((hour * 60) - Start) / (60f * hoursInDay);
            return (part - dayPart) * secondsInDay / speed;
        }

        public static string Told(float hour)
        {
            var minutes = (int)Math.Round(hour * 60);
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }
    }
}
