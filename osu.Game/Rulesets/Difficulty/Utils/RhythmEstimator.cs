// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Runtime.CompilerServices;
using osu.Game.Rulesets.Difficulty.Preprocessing;

namespace osu.Game.Rulesets.Difficulty.Utils
{
    /// <summary>
    /// Estimates the timing error of the next hit using phase-locked loops for patterns of one to eight hits.
    /// </summary>
    /// <remarks>
    /// Use one instance per independent sequence and process hits in play order. Group simultaneous hits
    /// before processing if they represent a single onset. Call <see cref="Reset"/> at a sequence break.
    /// All times are in clock-rate-adjusted milliseconds. The result is a local value in [0, 1] before
    /// any ruleset-specific scaling, strain decay or aggregation.
    /// </remarks>
    public sealed class RhythmEstimator
    {
        private const int max_period = 8;
        private const int max_paths = 128;
        private const double minimum_weight = 1e-10;
        private const double short_gap = 20;
        private const double rest_start = 800;
        private const double rest_end = 1200;

        // Each path assumes a different most recent reset. Keep the active indices in chronological
        // order and recycle the inactive suffix. Only indices move during compaction.
        private readonly Path[] paths = new Path[max_paths];
        private readonly int[] order = new int[max_paths];
        private int count;

        public RhythmEstimator()
        {
            for (int i = 0; i < order.Length; i++)
                order[i] = i;

            Reset();
        }

        /// <summary>
        /// Discards all history. The next interval initialises the estimator and returns zero.
        /// </summary>
        public void Reset()
        {
            count = 1;
            paths[order[0]].Initialise(1);
        }

        /// <summary>
        /// Processes a hit using its full Great window and the interval from its preceding object.
        /// </summary>
        public double Process(DifficultyHitObject current) => Process(current.StartTime, current.DeltaTime, current.HitWindowGreat / 2);

        /// <summary>
        /// Scores an observed onset against predictions made from earlier hits, then updates the trackers.
        /// Non-positive intervals and gaps of at least 1200 ms reset the sequence and return zero.
        /// </summary>
        /// <param name="startTime">Time of this onset.</param>
        /// <param name="deltaTime">Time since the preceding onset in this sequence.</param>
        /// <param name="hitWindowRadius">One-sided timing tolerance, floored to 1 ms.</param>
        public double Process(double startTime, double deltaTime, double hitWindowRadius)
        {
            if (!double.IsFinite(startTime) || !double.IsFinite(deltaTime) || !double.IsFinite(hitWindowRadius) ||
                deltaTime <= 0 || deltaTime >= rest_end)
            {
                Reset();
                return 0;
            }

            double window = Math.Max(1, hitWindowRadius);

            // Fade into a reset for near-simultaneous hits and long rests. The new path starts
            // after this hit, so its share contributes zero to the current prediction.
            double t = Math.Max(0, Math.Max(1 - deltaTime / short_gap, (deltaTime - rest_start) / (rest_end - rest_start)));
            double resetWeight = t * t * (3 - 2 * t);
            double result = 0;
            double retained = 0;

            for (int i = count - 1; i >= 0; i--)
            {
                ref Path path = ref paths[order[i]];
                path.Weight *= 1 - resetWeight;

                if (path.Weight < minimum_weight)
                    continue;

                retained += path.Weight;
                result += path.Weight * path.Process(startTime, deltaTime, window);
            }

            if (resetWeight > 0)
            {
                int live = 0;

                for (int i = 0; i < count; i++)
                {
                    if (paths[order[i]].Weight < minimum_weight)
                        continue;

                    if (live != i)
                        (order[live], order[i]) = (order[i], order[live]);

                    live++;
                }

                count = live;

                if (count == max_paths)
                {
                    // The two oldest paths have at least 127 hits in common. Approximate the older
                    // state by the newer one, preserving their combined weight for subsequent hits.
                    paths[order[1]].Weight += paths[order[0]].Weight;
                    int recycled = order[0];
                    count--;
                    Array.Copy(order, 1, order, 0, count);
                    order[count] = recycled;
                }

                paths[order[count++]].Initialise(Math.Max(0, 1 - retained));
            }

            return Math.Clamp(result, 0, 1);
        }

        private struct Path
        {
            public double Weight;

            private int hits;
            private Times times;
            private Phases phases;
            private Periods periods;

            public void Initialise(double weight)
            {
                Weight = weight;
                hits = 0;
                periods = default;
                // The warm-up below writes every time and phase before reading it.
            }

            public double Process(double time, double gap, double window)
            {
                if (hits == 0)
                    times[0] = time - gap;

                double sum = 0;
                double weights = 0;

                for (int k = 1; k <= Math.Min(hits + 1, max_period); k++)
                {
                    // A k-hit pattern has k phases sharing a single cycle duration.
                    ref Period period = ref periods[k - 1];
                    ref double phase = ref phases[k * (k - 1) / 2 + hits % k];
                    double measured = time - times[(hits + 1 - k) % (max_period + 1)];

                    if (hits < 2 * k - 1)
                    {
                        phase = time;
                        period.Duration = measured;
                        continue;
                    }

                    double predicted = phase + period.Duration;
                    double error = time - predicted;
                    double cost = 1 - Math.Exp(-error * error / (window * window));

                    // Weight predictions by past errors only. Longer patterns start with a neutral prior.
                    if (hits == 2 * k - 1 && k > 1)
                        period.Loss = 0.5;

                    double weight = Math.Exp(-8 * period.Loss) / (k * k);
                    sum += cost * weight;
                    weights += weight;
                    period.Loss += 0.35 * (cost - period.Loss);

                    // As the error grows, reacquire the phase and duration from the latest cycle.
                    phase = predicted + (0.65 + 0.35 * cost) * error;
                    double tracking = period.Duration + 0.20 * error;
                    period.Duration = Math.Clamp(tracking + cost * (measured - tracking), 0, rest_end * k);
                }

                times[++hits % (max_period + 1)] = time;
                return weights > 0 ? sum / weights : 0;
            }

            private struct Period
            {
                public double Duration;
                public double Loss;
            }

            [InlineArray(max_period + 1)]
            private struct Times
            {
                private double element;
            }

            [InlineArray(max_period * (max_period + 1) / 2)]
            private struct Phases
            {
                private double element;
            }

            [InlineArray(max_period)]
            private struct Periods
            {
                private Period element;
            }
        }
    }
}
