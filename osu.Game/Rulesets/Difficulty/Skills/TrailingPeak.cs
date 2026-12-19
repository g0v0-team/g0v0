// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Game.Rulesets.Difficulty.Utils;

namespace osu.Game.Rulesets.Difficulty.Skills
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

            foreach (var peak in Pieces(times, strains, decayBase, length))
                integral += peak.DecayTime > 0 ? peak.Top * kappa * (1 - Math.Exp(-peak.Span / kappa)) : peak.Top * peak.Span;

            return integral / length;
        }

        public static DecreasingRearrangement Curve(IReadOnlyList<double> times, IReadOnlyList<double> strains, double decayBase, double length, bool currentStrainOnly = false)
        {
            var curve = new DecreasingRearrangement(times.Count);

            foreach (var peak in pieces(times, strains, decayTime(decayBase), length, currentStrainOnly))
            {
                if (peak.Top > 0)
                    curve.AddDecaying(peak.Top, peak.Span, peak.DecayTime);
            }

            return curve;
        }

        public static IEnumerable<StrainPeak> Pieces(IReadOnlyList<double> times, IReadOnlyList<double> strains, double decayBase, double length)
            => pieces(times, strains, decayTime(decayBase), length, false);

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
        private static IEnumerable<StrainPeak> pieces(IReadOnlyList<double> times, IReadOnlyList<double> strains, double kappa, double length, bool currentStrainOnly)
        {
            int count = times.Count;
            if (count == 0)
                yield break;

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
                double edge = kappa > 0 && last >= 0 && last < count - 1 ? strains[last] * Math.Exp(-(u - (currentStrainOnly ? 0 : length) - times[last]) / kappa) : 0;

                if (span > 0)
                {
                    double decaying = 0;

                    if (edge > step)
                    {
                        decaying = Math.Min(span, step > 0 ? kappa * Math.Log(edge / step) : double.PositiveInfinity);
                        yield return new StrainPeak(u, decaying, edge, kappa);
                    }

                    if (span > decaying)
                        yield return new StrainPeak(u + decaying, span - decaying, step, 0);
                }

                u = next;
            }
        }

        /// <summary>
        /// The time in which the strain falls by a factor of e.
        /// </summary>
        private static double decayTime(double decayBase) => 1000 / Math.Log(1 / decayBase);
    }
}
