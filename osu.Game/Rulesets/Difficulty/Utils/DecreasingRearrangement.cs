// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using osu.Framework.Utils;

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

        public DecreasingRearrangement()
        {
        }

        internal DecreasingRearrangement(int objectCount)
        {
            // Each object can produce a plateau and a decay with two endpoints.
            negatedLevels.EnsureCapacity(3 * objectCount);
            changes.EnsureCapacity(3 * objectCount);
            pieces.EnsureCapacity(2 * objectCount);
        }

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

                advance(ref f, ref i, level);

                // The measure jumps at the level itself.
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

        /// <summary>
        /// Reads several percentiles in one decreasing-rearrangement sweep.
        /// Fractions must be in [0, 1] and in nonincreasing order; equal fractions are permitted.
        /// </summary>
        public void PercentilesDescending(ReadOnlySpan<double> fractions, Span<double> values)
        {
            if (values.Length != fractions.Length)
                throw new ArgumentException("The fractions and results must have the same length.");
            if (fractions.Overlaps(values))
                throw new ArgumentException("The fractions and results must not overlap.");

            for (int i = 0; i < fractions.Length; i++)
            {
                if (!(fractions[i] >= 0 && fractions[i] <= 1) || (i > 0 && fractions[i] > fractions[i - 1]))
                    throw new ArgumentException("Percentile fractions must be finite, in [0, 1], and nonincreasing.");
            }

            values.Clear();
            if (fractions.Length == 0 || !(TotalMeasure > 0))
                return;

            if (!double.IsFinite(TotalMeasure))
            {
                for (int i = 0; i < fractions.Length; i++)
                    values[i] = Percentile(fractions[i]);
                return;
            }

            sort();
            var f = new MeasureAbove();
            int query = 0;
            double tau = (1 - fractions[0]) * TotalMeasure;

            for (int i = 0; i < negatedLevels.Count && tau < TotalMeasure;)
            {
                double level = -negatedLevels[i];
                if (double.IsNaN(level))
                {
                    values[query..].Fill(double.NaN);
                    return;
                }

                if (f.Decaying > 0)
                {
                    double before = f.At(level);
                    while (tau < TotalMeasure && before > tau)
                    {
                        values[query++] = Math.Exp((f.K + f.P - tau) / f.Q);
                        if (query == fractions.Length)
                            return;
                        tau = (1 - fractions[query]) * TotalMeasure;
                    }
                }

                advance(ref f, ref i, level);
                double after = f.At(level);
                while (tau < TotalMeasure && after > tau)
                {
                    values[query++] = level;
                    if (query == fractions.Length)
                        return;
                    tau = (1 - fractions[query]) * TotalMeasure;
                }
            }
        }

        /// <summary>
        /// The weighted sum of sorted section peaks, with weights by rank, averaged over every alignment of the sections.
        /// </summary>
        /// <remarks>
        /// Fixed sections aligned to absolute time made the rating depend on the map's offset. By the layer cake identity,
        /// a weighted sum of sorted peaks is the integral over levels x of the weights of every section peaking above x.
        /// Averaged over all alignments, the number of such sections is the length of {t : s(t) > x} dilated by one section,
        /// divided by the section length. So the average needs no alignment, and moving the map in time changes nothing.
        /// Weights between whole ranks are interpolated linearly in their running sum.
        /// </remarks>
        public double WeightedSum(double length, Func<int, double> rankWeight)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

            if (negatedLevels.Count == 0)
                return 0;

            sort();

            // Read the rearranged curve in rank order. Between levels the inverse of F is
            // exponential with decay time Q. A jump in F gives a plateau at that level.
            var f = new MeasureAbove();
            double total = 0;
            double position = 0;
            int rank = 0;
            double weight = rankWeight(rank);

            void integrate(double top, double span, double decayTime)
            {
                while (span > 0)
                {
                    double remaining = (rank + 1.0) * length - position;
                    double step = Math.Min(span, remaining);
                    double area = decayTime > 0 ? -top * decayTime * double.ExpM1(-step / decayTime) : top * step;
                    total += area * weight;
                    position += step;
                    span -= step;

                    if (step == remaining)
                        weight = rankWeight(++rank);

                    if (span > 0 && decayTime > 0)
                        top *= Math.Exp(-step / decayTime);
                }
            }

            double high = -negatedLevels[0];

            for (int i = 0; i < negatedLevels.Count;)
            {
                double level = -negatedLevels[i];
                if (f.Decaying > 0)
                {
                    double span = level > 0 ? f.Q * (Math.Log(high) - Math.Log(level)) : TotalMeasure - position;
                    integrate(high, span, f.Q);
                }

                double plateau = 0;
                for (; i < negatedLevels.Count && -negatedLevels[i] == level; i++)
                {
                    if (changes[i].Decaying == 0)
                        plateau += changes[i].K;

                    f.Add(changes[i]);
                }

                if (f.Decaying == 0)
                    f.Q = 0;

                integrate(level, plateau, 0);
                high = level;
            }

            return total / length;
        }

        /// <summary>
        /// The weighted sum of the sorted peak over the trailing section, followed by the current strain, with the top of it
        /// reduced and sorted again, using continuous weights that decay by <paramref name="decayWeight"/> per section length.
        /// </summary>
        /// <remarks>
        /// Sorting all of M(u) gives its decreasing rearrangement E(tau): the level above which M spends a total time tau.
        /// The first <paramref name="reducedLength"/> of it is scaled from <paramref name="reducedBaseline"/> up to 1, and
        /// then everything is sorted again. Since only the measure of each superlevel set matters, nothing depends on
        /// where the map is in time, and small changes to times or strains make small changes to the result.
        /// </remarks>
        internal double ReducedWeightedSum(double length, double decayWeight, double reducedLength, double reducedBaseline)
        {
            sort();

            int levelCount = negatedLevels.Count;
            if (levelCount == 0)
                return 0;

            double reduced = Math.Min(reducedLength, TotalMeasure);
            var (negatedChunks, chunkLengths) = reducedChunks(reduced, reducedLength, reducedBaseline);
            int chunkCount = negatedChunks.Count;

            // Integrate W(G(x)) over x, where G(x) = (length of reduced chunks above x) + max(0, F(x) - reduced) and
            // W(m) = (1 - decayWeight^(m / length)) / (1 - decayWeight) is the weight of the first m of the sorted values.
            double beta = Math.Log(1 / decayWeight) / length;
            double norm = 1 - decayWeight;
            double weightOfFirst(double m) => (1 - Math.Exp(-beta * m)) / norm;

            var f = new MeasureAbove();
            double A = 0, sum = 0;

            // On (low, high) with no breakpoints inside.
            void integrate(double low, double high)
            {
                if (high <= low)
                    return;

                if (f.Q == 0)
                {
                    sum += weightOfFirst(A + Math.Max(0, f.K + f.P - reduced)) * (high - low);
                    return;
                }

                // F(x) - reduced changes sign once, at x = crossing.
                double crossing = Math.Exp((f.K + f.P - reduced) / f.Q);
                double split = Math.Clamp(crossing, low, high);
                sum += weightOfFirst(A) * (high - split);

                if (split > low)
                {
                    double c = A - reduced + f.K + f.P;
                    double q = f.Q;
                    double antiderivative(double x) => x <= 0 ? 0 : (x - x * Math.Exp(-beta * (c - q * Math.Log(x))) / (beta * q + 1)) / norm;
                    sum += antiderivative(split) - antiderivative(low);
                }
            }

            int li = 0, ci = 0;
            double highX = Math.Max(-negatedLevels[0], chunkCount > 0 ? -negatedChunks[0] : 0);

            while (li < levelCount || ci < chunkCount)
            {
                double next = Math.Max(li < levelCount ? -negatedLevels[li] : 0, ci < chunkCount ? -negatedChunks[ci] : 0);
                integrate(next, highX);

                advance(ref f, ref li, next);

                for (; ci < chunkCount && -negatedChunks[ci] == next; ci++)
                    A += chunkLengths[ci];

                highX = next;
            }

            integrate(0, highX);
            return sum;
        }

        /// <summary>
        /// The first <paramref name="reduced"/> of the decreasing rearrangement E(tau), scaled, in chunks short enough to be
        /// scaled at their middle, sorted from the highest value down.
        /// </summary>
        /// <remarks>
        /// E(tau) is constant where F jumps and smooth in between. Chunks are split there, so neither error is first order.
        /// </remarks>
        private (List<double> negatedValues, List<double> lengths) reducedChunks(double reduced, double reducedLength, double reducedBaseline)
        {
            const double chunk_length = 4;

            var negatedValues = new List<double>((int)(reduced / chunk_length) + 1);
            var lengths = new List<double>(negatedValues.Capacity);

            void addSegment(double from, double to, MeasureAbove segment, double constant)
            {
                to = Math.Min(to, reduced);

                for (double a = from; a < to;)
                {
                    double b = Math.Min(to, a + chunk_length);
                    double middle = (a + b) / 2;
                    double value = segment.Q > 0 ? Math.Exp((segment.K + segment.P - middle) / segment.Q) : constant;
                    double scale = Math.Log10(Interpolation.Lerp(1, 10, Math.Clamp(middle / reducedLength, 0, 1)));
                    negatedValues.Add(-(value * Interpolation.Lerp(reducedBaseline, 1, scale)));
                    lengths.Add(b - a);
                    a = b;
                }
            }

            var f = new MeasureAbove();
            double previous = 0;

            for (int i = 0; i < negatedLevels.Count && previous < reduced;)
            {
                double level = -negatedLevels[i];

                // Strictly above this level F has no jumps, so E(tau) inverts it.
                double above = f.At(level);
                if (f.Q > 0)
                    addSegment(previous, above, f, 0);

                advance(ref f, ref i, level);

                // F jumps at the level itself, where E(tau) stays at the level.
                double below = f.At(level);
                addSegment(Math.Max(previous, above), below, default, level);
                previous = Math.Max(previous, below);
            }

            CollectionsMarshal.AsSpan(negatedValues).Sort(CollectionsMarshal.AsSpan(lengths));
            return (negatedValues, lengths);
        }

        private void advance(ref MeasureAbove f, ref int i, double level)
        {
            for (; i < negatedLevels.Count && -negatedLevels[i] == level; i++)
                f.Add(changes[i]);

            if (f.Decaying == 0)
            {
                f.P = 0;
                f.Q = 0;
            }
        }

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
