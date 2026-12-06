using UnityEngine;

namespace Ceui.Runtime
{
    public interface IUiClock
    {
        double NowMilliseconds { get; }
    }

    internal sealed class RealtimeUiClock : IUiClock
    {
        public double NowMilliseconds => Time.realtimeSinceStartupAsDouble * 1000.0;
    }

    internal static class UiMotion
    {
        internal static float EaseOut(float progress) =>
            Cubic(progress, PilotTokens.EaseOutX1, PilotTokens.EaseOutY1,
                PilotTokens.EaseOutX2, PilotTokens.EaseOutY2);

        internal static float Ease(float progress) =>
            Cubic(progress, PilotTokens.EaseX1, PilotTokens.EaseY1,
                PilotTokens.EaseX2, PilotTokens.EaseY2);

        private static float Cubic(float progress, float x1, float y1, float x2, float y2)
        {
            if (progress <= 0f || progress >= 1f)
                return Mathf.Clamp01(progress);

            // Solve x(t) before evaluating y(t).
            var low = 0f;
            var high = 1f;
            for (var iteration = 0; iteration < 18; iteration++)
            {
                var mid = (low + high) * 0.5f;
                if (Coordinate(mid, x1, x2) < progress)
                    low = mid;
                else
                    high = mid;
            }
            return Coordinate((low + high) * 0.5f, y1, y2);
        }

        private static float Coordinate(float t, float a, float b)
        {
            var complement = 1f - t;
            return 3f * complement * complement * t * a + 3f * complement * t * t * b + t * t * t;
        }
    }
}
