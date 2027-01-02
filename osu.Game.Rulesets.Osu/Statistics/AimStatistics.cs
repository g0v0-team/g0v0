// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Rulesets.Osu.Statistics
{
    /// <summary>
    /// Mean signed playfield offsets and ten times the population standard deviation of each axis and radius.
    /// </summary>
    internal readonly record struct AimStatistics(double BiasX, double BiasY, double UnstableRateX, double UnstableRateY, double DistanceUnstableRate)
    {
        public double Bias => double.Hypot(BiasX, BiasY);

        public static AimStatistics? Calculate(IEnumerable<HitEvent> events)
        {
            int count = 0;
            var x = new Deviation();
            var y = new Deviation();
            var distance = new Deviation();

            foreach (var e in events)
            {
                if (!e.Result.IsHit() || e.Position is not { } position || e.HitObject is not HitCircle circle || circle is SliderTailCircle)
                    continue;

                var offset = position - circle.StackedPosition;
                if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y))
                    continue;

                count++;
                x.Add(offset.X, count);
                y.Add(offset.Y, count);
                distance.Add(double.Hypot(offset.X, offset.Y), count);
            }

            if (count == 0)
                return null;

            return new AimStatistics(x.Mean, y.Mean, x.Rate(count), y.Rate(count), distance.Rate(count));
        }

        private struct Deviation
        {
            public double Mean { get; private set; }

            private double sumOfSquares;

            public void Add(double sample, int count)
            {
                double delta = sample - Mean;
                Mean += delta / count;
                sumOfSquares += delta * (sample - Mean);
            }

            public readonly double Rate(int count) => 10 * Math.Sqrt(sumOfSquares / count);
        }
    }
}
