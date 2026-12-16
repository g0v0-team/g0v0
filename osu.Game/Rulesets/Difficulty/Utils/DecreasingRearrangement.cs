// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace osu.Game.Rulesets.Difficulty.Utils
{
    /// <summary>
    /// A difficulty curve over time, rated by how much of it lies above each level rather than by where it lies.
    /// </summary>
    /// <remarks>
    /// The curve is given as pieces, each either constant or decaying exponentially, with the measure (usually the time)
    /// it spans. Its decreasing rearrangement E(tau) is the level above which the curve spends a total measure tau.
    /// Percentiles and means of the curve read E(tau), so nothing depends on where pieces are in time or on how a beatmap
    /// would be cut into sections, and small changes to the curve make small changes to the result.
    /// </remarks>
    public sealed class DecreasingRearrangement
    {
        private readonly List<double> negatedLevels = new List<double>();
        private readonly List<MeasureAbove> changes = new List<MeasureAbove>();
        private readonly List<(double top, double measure, double kappa)> pieces = new List<(double, double, double)>();

        private bool sorted = true;

        /// <summary>
        /// The total measure of every piece above zero.
        /// </summary>
        public double TotalMeasure { get; private set; }

        /// <summary>
        /// Adds a piece that stays at <paramref name="level"/> (zero or more) over <paramref name="measure"/>.
        /// </summary>
        public void AddConstant(double level, double measure)
        {
            if (!(measure > 0))
                return;

            level = Math.Max(0, level);
            pieces.Add((level, measure, 0));
            TotalMeasure += measure;

            // Measure at zero lies above no level, but still counts towards means and percentiles.
            if (level == 0)
                return;

            negatedLevels.Add(-level);
            changes.Add(new MeasureAbove(measure, 0, 0, 0));
            sorted = false;
        }

        /// <summary>
        /// Adds a piece that starts at <paramref name="top"/> and falls by a factor of e every <paramref name="kappa"/>,
        /// over <paramref name="measure"/>.
        /// </summary>
        public void AddDecaying(double top, double measure, double kappa)
        {
            if (!(top > 0) || !(measure > 0))
                return;

            if (!(kappa > 0) || double.IsPositiveInfinity(kappa))
            {
                AddConstant(top, measure);
                return;
            }

            // Above x, the piece spends kappa ln(top / x) until it ends at its bottom, and all of its measure below that.
            double logTop = Math.Log(top);
            negatedLevels.Add(-top);
            changes.Add(new MeasureAbove(0, kappa * logTop, kappa, 1));
            negatedLevels.Add(-(top * Math.Exp(-measure / kappa)));
            changes.Add(new MeasureAbove(measure, -kappa * logTop, -kappa, -1));
            pieces.Add((top, measure, kappa));
            TotalMeasure += measure;
            sorted = false;
        }

        /// <summary>
        /// E(<paramref name="tau"/>): the highest level above which the curve spends more than <paramref name="tau"/>.
        /// </summary>
        public double ValueAt(double tau)
        {
            if (tau < 0 || tau >= TotalMeasure)
                return 0;

            sort();

            var f = new MeasureAbove();

            for (int i = 0; i < negatedLevels.Count;)
            {
                double level = -negatedLevels[i];

                // Strictly above this level the measure above x falls smoothly, and E(tau) inverts it.
                if (f.Decaying > 0 && f.At(level) > tau)
                    return Math.Exp((f.K + f.P - tau) / f.Q);

                for (; i < negatedLevels.Count && -negatedLevels[i] == level; i++)
                    f.Add(changes[i]);

                if (f.Decaying == 0)
                {
                    f.P = 0;
                    f.Q = 0;
                }

                // The measure above x jumps at the level itself, where E(tau) stays at the level.
                if (f.At(level) > tau)
                    return level;
            }

            return 0;
        }

        /// <summary>
        /// The integral of g(E(tau)) over the whole measure, which equals the integral of g over the curve.
        /// </summary>
        /// <remarks>
        /// Exact over constant pieces. Over decaying pieces it uses an eight point Gauss-Legendre rule.
        /// </remarks>
        public double Integrate(Func<double, double> g)
        {
            double sum = 0;

            foreach (var (top, measure, kappa) in pieces)
            {
                if (kappa == 0)
                {
                    sum += g(top) * measure;
                    continue;
                }

                double half = measure / 2;

                for (int j = 0; j < gauss_nodes.Length; j++)
                {
                    sum += gauss_weights[j] * half * g(top * Math.Exp(-(half + half * gauss_nodes[j]) / kappa));
                    sum += gauss_weights[j] * half * g(top * Math.Exp(-(half - half * gauss_nodes[j]) / kappa));
                }
            }

            return sum;
        }

        /// <summary>
        /// The mean of g over the curve.
        /// </summary>
        public double Mean(Func<double, double> g) => TotalMeasure > 0 ? Integrate(g) / TotalMeasure : 0;

        /// <summary>
        /// The power mean of order <paramref name="p"/> over the curve.
        /// </summary>
        public double PowerMean(double p) => Math.Pow(Mean(x => Math.Pow(x, p)), 1 / p);

        /// <summary>
        /// The level below which a fraction <paramref name="fraction"/> of the measure lies.
        /// </summary>
        public double Percentile(double fraction) => ValueAt((1 - fraction) * TotalMeasure);

        private void sort()
        {
            if (sorted)
                return;

            CollectionsMarshal.AsSpan(negatedLevels).Sort(CollectionsMarshal.AsSpan(changes));
            sorted = true;
        }

        private static readonly double[] gauss_nodes = { 0.1834346424956498, 0.5255324099163290, 0.7966664774136267, 0.9602898564975363 };
        private static readonly double[] gauss_weights = { 0.3626837833783620, 0.3137066458778873, 0.2223810344533745, 0.1012285362903763 };

        /// <summary>
        /// K + P - Q ln x: between breakpoints, the measure the curve spends above the level x. A constant piece above x counts
        /// its whole measure, and a piece decaying from a counts kappa ln(a / x), down to where it ends.
        /// </summary>
        private struct MeasureAbove
        {
            public double K, P, Q;

            /// <summary>
            /// The number of decaying pieces that x is inside. Kept apart from Q so rounding cannot leave a stale slope.
            /// </summary>
            public int Decaying;

            public MeasureAbove(double k, double p, double q, int decaying)
            {
                K = k;
                P = p;
                Q = q;
                Decaying = decaying;
            }

            public void Add(MeasureAbove change)
            {
                K += change.K;
                P += change.P;
                Q += change.Q;
                Decaying += change.Decaying;
            }

            public readonly double At(double x) => Decaying > 0 ? K + P - Q * Math.Log(x) : K;
        }
    }
}
