// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using osu.Game.Rulesets.Osu.Configuration;
using osuTK;

namespace osu.Game.Rulesets.Osu.Replays.CursorDance
{
    internal static class CursorDanceMoverEvaluator
    {
        public static Vector2 Evaluate(CursorDanceMover mover, double time, double startTime, double endTime, Vector2 startPosition, Vector2 endPosition, int index, Vector2? previousPoint, Vector2? nextPoint)
        {
            if (endTime <= startTime)
                return endPosition;

            float t = (float)Math.Clamp((time - startTime) / (endTime - startTime), 0, 1);

            if (t <= 0)
                return startPosition;

            if (t >= 1)
                return endPosition;

            if (Vector2.DistanceSquared(startPosition, endPosition) < 0.0001f)
                return endPosition;

            switch (mover)
            {
                case CursorDanceMover.Linear:
                    return evaluateLinear(t, startPosition, endPosition);

                case CursorDanceMover.Bezier:
                    return evaluateBezier(t, startPosition, endPosition, index);

                case CursorDanceMover.HalfCircle:
                    return evaluateHalfCircle(t, startPosition, endPosition, index);

                case CursorDanceMover.Axis:
                    return evaluateAxis(t, startPosition, endPosition);

                case CursorDanceMover.Spline:
                default:
                    return evaluateSpline(t, startPosition, endPosition, previousPoint, nextPoint);
            }
        }

        private static Vector2 evaluateLinear(float t, Vector2 start, Vector2 end)
        {
            float eased = 1 - (1 - t) * (1 - t);
            return lerp(start, end, eased);
        }

        private static Vector2 evaluateBezier(float t, Vector2 start, Vector2 end, int index)
        {
            Vector2 delta = end - start;
            float distance = delta.Length;

            if (distance < 0.001f)
                return end;

            Vector2 normal = new Vector2(-delta.Y, delta.X) / distance;
            float side = index % 2 == 0 ? 1 : -1;
            float offset = Math.Min(distance * 0.25f, 120f) * side;

            Vector2 c1 = start + delta * 0.25f + normal * offset;
            Vector2 c2 = start + delta * 0.75f + normal * offset;

            float u = 1 - t;
            return u * u * u * start
                   + 3 * u * u * t * c1
                   + 3 * u * t * t * c2
                   + t * t * t * end;
        }

        private static Vector2 evaluateHalfCircle(float t, Vector2 start, Vector2 end, int index)
        {
            Vector2 delta = end - start;
            float radius = delta.Length / 2;
            Vector2 center = (start + end) / 2;

            float startAngle = MathF.Atan2(start.Y - center.Y, start.X - center.X);
            float sweep = (index % 2 == 0 ? 1 : -1) * MathF.PI;
            float angle = startAngle + sweep * t;

            return center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }

        private static Vector2 evaluateAxis(float t, Vector2 start, Vector2 end)
        {
            Vector2 delta = end - start;
            Vector2 elbow = Math.Abs(delta.X) >= Math.Abs(delta.Y)
                ? new Vector2(end.X, start.Y)
                : new Vector2(start.X, end.Y);

            float firstLength = Vector2.Distance(start, elbow);
            float secondLength = Vector2.Distance(elbow, end);
            float totalLength = firstLength + secondLength;

            if (totalLength < 0.001f)
                return end;

            float eased = MathF.Sin(t * MathF.PI / 2);
            float travelled = eased * totalLength;

            if (travelled <= firstLength && firstLength > 0)
                return lerp(start, elbow, travelled / firstLength);

            if (secondLength <= 0)
                return end;

            return lerp(elbow, end, Math.Clamp((travelled - firstLength) / secondLength, 0, 1));
        }

        private static Vector2 evaluateSpline(float t, Vector2 start, Vector2 end, Vector2? previousPoint, Vector2? nextPoint)
        {
            Vector2 delta = end - start;
            Vector2 previous = previousPoint ?? start - delta;
            Vector2 next = nextPoint ?? end + delta;

            // Catmull-Rom style tangents, converted to cubic Hermite control vectors.
            Vector2 tangentStart = (end - previous) * 0.5f;
            Vector2 tangentEnd = (next - start) * 0.5f;

            float t2 = t * t;
            float t3 = t2 * t;

            float h00 = 2 * t3 - 3 * t2 + 1;
            float h10 = t3 - 2 * t2 + t;
            float h01 = -2 * t3 + 3 * t2;
            float h11 = t3 - t2;

            return h00 * start + h10 * tangentStart + h01 * end + h11 * tangentEnd;
        }

        private static Vector2 lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * t;
    }
}
