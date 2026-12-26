// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osuTK;

namespace osu.Game.Rulesets.Osu.Difficulty.Preprocessing
{
    /// <summary>
    /// How Touch Device is played without Relax. A touch on a circle moves the cursor there and clicks, so jumps can be
    /// tapped directly with either of two fingers. Flow and streams are played with one finger dragging the cursor while
    /// two others tap empty space, and the dragging hand can cover objects that appear below it.
    /// </summary>
    public static class TouchModel
    {
        /// <summary>
        /// How strongly a directly tapped jump is eased by the finger that taps it travelling less than the cursor:
        /// aim difficulty is multiplied by that finger's speed as a share of the cursor's, to this power.
        /// </summary>
        public const double DIRECT_EXPONENT = 0.25;

        /// <summary>
        /// How much harder reading gets per share of on-screen objects the dragging hand covers.
        /// </summary>
        public const double OCCLUSION_WEIGHT = 1;

        // A finger that taps a circle directly lifts and lands again, so it never travels less than this much (osu! pixels)
        // for a circle of reference_radius, and proportionally more for smaller circles.
        private const double landing_distance = 30;
        private const double reference_radius = 36;

        private const double fingertip_radius = 24;
        private const double hand_reach = 180;
        private const double hand_half_angle = 40 * Math.PI / 180;

        private const int max_lookback = 64;

        /// <summary>
        /// How far an object is tapped directly rather than dragged, from its two-finger speed share: fully below 0.5, not at all from 0.9.
        /// </summary>
        public static double DirectShare(double touchDirectFactor) => 1 - smoothstep(touchDirectFactor, 0.5, 0.9);

        public static bool AppliesTo(IEnumerable<Mod> mods) => mods.Any(m => m is OsuModTouchDevice) && !mods.Any(m => m is OsuModRelax);

        public static void Apply(List<OsuDifficultyHitObject> objects)
        {
            int n = objects.Count + 1;
            if (n < 3)
                return;

            var centres = new Vector2[n];
            double[] time = new double[n];
            double[] radius = new double[n];

            for (int i = 0; i < n; i++)
            {
                var head = (OsuHitObject)(i == 0 ? objects[0].LastObject : objects[i - 1].BaseObject);
                centres[i] = head.StackedPosition;
                radius[i] = head is Spinner ? 0 : head.Radius;
                double start = i == 0 ? objects[0].StartTime - objects[0].DeltaTime : objects[i - 1].StartTime;
                time[i] = i == 0 ? start : Math.Max(start, time[i - 1] + 0.001);
            }

            double gap(int i, int j) => radius[i] == 0 || radius[j] == 0 ? 0 : Math.Max(0, (centres[j] - centres[i]).Length - radius[i] - radius[j]);
            double edge(int i, int j) => gap(i, j) * gap(i, j) / (time[j] - time[i]);

            // Two-finger assignment with back pointers. State m: the idle finger last tapped head j - m, 0 = free.
            int window = Math.Min(n, max_lookback);
            double[] cost = new double[window + 1];
            double[] next = new double[window + 1];
            int[,] from = new int[n, window + 1];
            Array.Fill(cost, double.PositiveInfinity);
            cost[0] = 0;

            for (int j = 0; j + 1 < n; j++)
            {
                Array.Fill(next, double.PositiveInfinity);
                double move = edge(j, j + 1);

                for (int m = 0; m <= window; m++)
                {
                    if (double.IsPositiveInfinity(cost[m]))
                        continue;

                    int aged = m == 0 || m + 1 > window ? 0 : m + 1;

                    if (cost[m] + move < next[aged])
                    {
                        next[aged] = cost[m] + move;
                        from[j + 1, aged] = m;
                    }

                    double other = cost[m] + (m == 0 ? 0 : edge(j - m, j + 1));

                    if (other < next[1])
                    {
                        next[1] = other;
                        from[j + 1, 1] = m;
                    }
                }

                (cost, next) = (next, cost);
            }

            int state = 0;
            for (int m = 1; m <= window; m++)
                if (cost[m] < cost[state]) state = m;

            // previousTap[j]: the head that the finger tapping j last tapped, or -1.
            int[] previousTap = new int[n];
            previousTap[0] = -1;
            int[] states = new int[n];
            states[n - 1] = state;
            for (int j = n - 1; j > 0; j--)
                states[j - 1] = from[j, states[j]];

            int[] lastOfFinger = { 0, -1 }; // finger 0 tapped head 0
            int current = 0;

            for (int j = 1; j < n; j++)
            {
                // Only a switch of fingers leads to state 1: staying ages the idle finger to 2 or more, or keeps it free.
                bool switched = states[j] == 1;

                if (switched)
                    current = 1 - current;

                previousTap[j] = lastOfFinger[current];
                lastOfFinger[current] = j;
            }

            for (int j = 1; j < n; j++)
            {
                var obj = objects[j - 1];
                double single = gap(j - 1, j) / (time[j] - time[j - 1]);
                int p = previousTap[j];
                // A finger with no earlier tap is taken to have had two object gaps to get ready.
                double fingerTime = p < 0 ? 2 * (time[j] - time[j - 1]) : time[j] - time[p];
                // Only a finger that actually moves needs to land again: none if it taps within one radius of where it was,
                // all of it from two radii on.
                double landing = radius[j] > 0 ? landing_distance * reference_radius / radius[j] : 0;
                if (p >= 0 && radius[j] > 0)
                {
                    double moved = (centres[j] - centres[p]).Length;
                    landing *= Math.Clamp(moved / radius[j] - 1, 0, 1);
                }
                double two = ((p < 0 ? 0 : gap(p, j)) + landing) / fingerTime;
                obj.TouchDirectFactor = single > 0 ? Math.Min(1, two / single) : 1;
            }

            // Occlusion while dragging: objects on screen that sit under the fingertip or the hand below it.
            for (int k = 0; k < objects.Count; k++)
            {
                var obj = objects[k];
                double drag = 1 - DirectShare(obj.TouchDirectFactor);
                if (drag <= 0 || obj.BaseObject is Spinner)
                    continue;

                Vector2 cursor = ((OsuHitObject)obj.BaseObject).StackedPosition;
                int visible = 0, covered = 0;

                for (int q = k + 1; q < objects.Count; q++)
                {
                    var other = objects[q];
                    if (other.StartTime - other.Preempt > obj.StartTime)
                        break;
                    if (other.BaseObject is Spinner)
                        continue;

                    visible++;
                    Vector2 offset = ((OsuHitObject)other.BaseObject).StackedPosition - cursor;
                    double distance = offset.Length;

                    if (distance <= fingertip_radius ||
                        (distance <= hand_reach && offset.Y > 0 && Math.Atan2(Math.Abs(offset.X), offset.Y) <= hand_half_angle))
                        covered++;
                }

                obj.TouchOcclusion = visible == 0 ? 0 : drag * covered / visible;
            }
        }

        private static double smoothstep(double x, double lo, double hi)
        {
            double t = Math.Clamp((x - lo) / (hi - lo), 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
