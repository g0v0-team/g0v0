// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using osu.Framework.Utils;

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    /// <summary>
    /// The peak strain over the trailing section, M(u) = max s on (u - length, u], for a strain that jumps at each object
    /// and decays exponentially in between. Sections aligned to absolute time sample it once per section, so the rating
    /// moved with the map's offset. Averaging over every alignment uses all of it instead, and needs no alignment.
    /// </summary>
    internal static class TrailingPeak
    {
        /// <summary>
        /// The sum of section peaks averaged over every alignment of the sections: the integral of M(u) over the section length.
        /// </summary>
        public static double AverageSum(IReadOnlyList<double> times, IReadOnlyList<double> strains, double decayBase, double length)
        {
            double kappa = decayTime(decayBase);
            double integral = 0;

            pieces(times, strains, kappa, length, false, (top, span, decaying) =>
                integral += decaying ? top * kappa * (1 - Math.Exp(-span / kappa)) : top * span);

            return integral / length;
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
        public static double WeightedSum(IReadOnlyList<double> times, IReadOnlyList<double> strains, double decayBase, double length, Func<int, double> rankWeight)
        {
            // Evaluates the integral exactly in O(n log n). The set {t : s(t) > x} dilated by a section is where M(u)
            // exceeds x, so its length is F(x), and the piecewise linear C(F / L) integrates in closed form.

            int count = times.Count;
            if (count == 0)
                return 0;

            double kappa = decayTime(decayBase);
            var (negatedLevels, changes, _) = levelChanges(times, strains, kappa, length, false);

            double end = times[^1] + length;
            int cells = (int)Math.Ceiling((end - times[0]) / length) + 2;
            double[] cumulative = new double[cells + 2];
            for (int j = 0; j <= cells; j++)
                cumulative[j + 1] = cumulative[j] + rankWeight(j);

            var f = new TimeAbove();
            double total = 0;

            static double antiderivative(double a0, double b0, double x) => x <= 0 ? 0 : a0 * x - b0 * (x * Math.Log(x) - x);

            // Integrate C(F(x) / L) over (low, high), with no breakpoints of F inside.
            void integrate(double low, double high)
            {
                if (high <= low)
                    return;

                double x2 = high;
                int cell = Math.Min((int)Math.Floor(Math.Min(f.At(x2) / length, cells) + 1e-12), cells);

                while (x2 > low)
                {
                    // Moving down, F grows. The next whole number of sections it reaches bounds this sub-interval.
                    // A crossing at or above x2 was already reached, and rounding put the cell one low.
                    double x1 = low;

                    if (f.Q > 0)
                    {
                        for (; cell < cells; cell++)
                        {
                            double crossing = Math.Exp((f.K + f.P - (cell + 1) * length) / f.Q);

                            if (crossing < x2)
                            {
                                if (crossing > low)
                                    x1 = crossing;
                                break;
                            }
                        }
                    }

                    double weight = cell < cells ? cumulative[cell + 1] - cumulative[cell] : 0;
                    double baseline = cumulative[cell] - cell * weight;

                    if (f.Q > 0 && cell < cells)
                    {
                        double a0 = baseline + weight * (f.K + f.P) / length;
                        double b0 = weight * f.Q / length;
                        total += antiderivative(a0, b0, x2) - antiderivative(a0, b0, x1);
                    }
                    else
                        total += (baseline + weight * Math.Min(f.At(Math.Max(x1, 1e-300)) / length, cells)) * (x2 - x1);

                    // Below the crossing F has reached the next whole number of sections.
                    x2 = x1;
                    cell++;
                }
            }

            double high = negatedLevels.Count > 0 ? -negatedLevels[0] : 0;

            for (int i = 0; i < negatedLevels.Count;)
            {
                double level = -negatedLevels[i];
                integrate(level, high);
                i = descend(negatedLevels, changes, i, level, kappa, ref f);
                high = level;
            }

            integrate(0, high);
            return total;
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
        public static double ReducedWeightedSum(IReadOnlyList<double> times, IReadOnlyList<double> strains, double decayBase, double length,
                                                double decayWeight, double reducedLength, double reducedBaseline)
        {
            double kappa = decayTime(decayBase);
            var (negatedLevels, changes, totalTime) = levelChanges(times, strains, kappa, length, true);

            int levelCount = negatedLevels.Count;
            if (levelCount == 0)
                return 0;

            double reduced = Math.Min(reducedLength, totalTime);
            var (negatedChunks, chunkLengths) = reducedChunks(negatedLevels, changes, kappa, reduced, reducedLength, reducedBaseline);
            int chunkCount = negatedChunks.Count;

            // Integrate W(G(x)) over x, where G(x) = (length of reduced chunks above x) + max(0, F(x) - reduced) and
            // W(m) = (1 - decayWeight^(m / length)) / (1 - decayWeight) is the weight of the first m of the sorted values.
            double beta = Math.Log(1 / decayWeight) / length;
            double norm = 1 - decayWeight;
            double weightOfFirst(double m) => (1 - Math.Exp(-beta * m)) / norm;

            var f = new TimeAbove();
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

                li = descend(negatedLevels, changes, li, next, kappa, ref f);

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
        private static (List<double> negatedValues, List<double> lengths) reducedChunks(List<double> negatedLevels, List<TimeAbove> changes, double kappa,
                                                                                         double reduced, double reducedLength, double reducedBaseline)
        {
            const double chunk_length = 4;

            var negatedValues = new List<double>((int)(reduced / chunk_length) + 1);
            var lengths = new List<double>(negatedValues.Capacity);

            void addSegment(double from, double to, TimeAbove segment, double constant)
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

            var f = new TimeAbove();
            double previous = 0;

            for (int i = 0; i < negatedLevels.Count && previous < reduced;)
            {
                double level = -negatedLevels[i];

                // Strictly above this level F has no jumps, so E(tau) inverts it.
                double above = f.At(level);
                if (f.Q > 0)
                    addSegment(previous, above, f, 0);

                i = descend(negatedLevels, changes, i, level, kappa, ref f);

                // F jumps at the level itself, where E(tau) stays at the level.
                double below = f.At(level);
                addSegment(Math.Max(previous, above), below, default, level);
                previous = Math.Max(previous, below);
            }

            CollectionsMarshal.AsSpan(negatedValues).Sort(CollectionsMarshal.AsSpan(lengths));
            return (negatedValues, lengths);
        }

        /// <summary>
        /// The levels at which F changes as x falls, negated and sorted so the highest comes first, each with its change,
        /// and the total time M spends above zero.
        /// </summary>
        private static (List<double> negatedLevels, List<TimeAbove> changes, double totalTime) levelChanges(IReadOnlyList<double> times, IReadOnlyList<double> strains,
                                                                                                           double kappa, double length, bool currentStrainOnly)
        {
            var negatedLevels = new List<double>(4 * times.Count);
            var changes = new List<TimeAbove>(4 * times.Count);

            pieces(times, strains, kappa, length, currentStrainOnly, (top, span, decaying) =>
            {
                if (!decaying)
                {
                    negatedLevels.Add(-top);
                    changes.Add(new TimeAbove(span, 0, 0));
                    return;
                }

                double logTop = Math.Log(top);
                negatedLevels.Add(-top);
                changes.Add(new TimeAbove(0, kappa * logTop, kappa));
                negatedLevels.Add(-(top * Math.Exp(-span / kappa)));
                changes.Add(new TimeAbove(span, -kappa * logTop, -kappa));
            });

            double totalTime = 0;
            foreach (var change in changes)
                totalTime += change.K;

            CollectionsMarshal.AsSpan(negatedLevels).Sort(CollectionsMarshal.AsSpan(changes));
            return (negatedLevels, changes, totalTime);
        }

        /// <summary>
        /// Applies every change at <paramref name="level"/>, from index <paramref name="i"/> on, and returns the index after them.
        /// </summary>
        private static int descend(List<double> negatedLevels, List<TimeAbove> changes, int i, double level, double kappa, ref TimeAbove f)
        {
            for (; i < negatedLevels.Count && negatedLevels[i] == -level; i++)
                f.Add(changes[i]);

            // Q is a sum of whole kappas. Rounding in the running sums must not leave a stale slope behind.
            if (f.Q < kappa / 2)
            {
                f.Q = 0;
                f.P = 0;
            }

            return i;
        }

        /// <summary>
        /// Splits M(u) over [first object, last object + length) into pieces, reported as (top, span, decaying).
        /// A decaying piece starts at its top and decays at the strain's rate; a constant piece stays at its top.
        /// </summary>
        /// <remarks>
        /// M(u) is the larger of the highest jump still inside the window, kept in a monotone deque, and the strain
        /// decaying from the window's left edge. Between window events that gives at most one piece of each kind.
        /// Nothing follows the last object, as with fixed sections, which end with the section holding it.
        /// With <paramref name="currentStrainOnly"/>, a jump that left the window is followed by the strain at u instead,
        /// as sections that hold each peak for one section length and then drop to the current strain do.
        /// </remarks>
        private static void pieces(IReadOnlyList<double> times, IReadOnlyList<double> strains, double kappa, double length, bool currentStrainOnly,
                                   Action<double, double, bool> piece)
        {
            int count = times.Count;
            if (count == 0)
                return;

            int[] deque = new int[count];
            int head = 0, tail = 0;
            int entered = 0, left = 0;
            double u = times[0];
            double end = times[count - 1] + length;

            while (u < end)
            {
                while (entered < count && times[entered] <= u)
                {
                    while (tail > head && strains[deque[tail - 1]] <= strains[entered])
                        tail--;
                    deque[tail++] = entered++;
                }

                while (left < count && times[left] + length <= u)
                {
                    if (tail > head && deque[head] == left)
                        head++;
                    left++;
                }

                double next = Math.Min(end, Math.Min(entered < count ? times[entered] : double.PositiveInfinity, left < count ? times[left] + length : double.PositiveInfinity));
                double span = next - u;
                double step = tail > head ? strains[deque[head]] : 0;

                int last = left - 1;
                double edge = last >= 0 && last < count - 1 ? strains[last] * Math.Exp(-(u - (currentStrainOnly ? 0 : length) - times[last]) / kappa) : 0;

                if (span > 0)
                {
                    double decaying = 0;

                    if (edge > step)
                    {
                        decaying = Math.Min(span, step > 0 ? kappa * Math.Log(edge / step) : double.PositiveInfinity);
                        piece(edge, decaying, true);
                    }

                    if (step > 0 && span > decaying)
                        piece(step, span - decaying, false);
                }

                u = next;
            }
        }

        /// <summary>
        /// The time in which the strain falls by a factor of e.
        /// </summary>
        private static double decayTime(double decayBase) => 1000 / Math.Log(1 / decayBase);

        /// <summary>
        /// F(x) = K + P - Q ln x: between breakpoints, the time M spends above the level x. Above x, a constant piece
        /// counts its whole span, and a piece decaying from a counts kappa ln(a / x), down to where it ends.
        /// </summary>
        private struct TimeAbove
        {
            public double K, P, Q;

            public TimeAbove(double k, double p, double q)
            {
                K = k;
                P = p;
                Q = q;
            }

            public void Add(TimeAbove change)
            {
                K += change.K;
                P += change.P;
                Q += change.Q;
            }

            public readonly double At(double x) => Q > 0 ? K + P - Q * Math.Log(x) : K + P;
        }
    }
}
