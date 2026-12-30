// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;

namespace osu.Game.Rulesets.Mania.Difficulty.Calculators
{
    /// <summary>
    /// Keeps the exact constant-piece rank distribution across intermediate Mania calculations.
    /// The input curves are still evaluated by the reference algorithm; the sorted union grid
    /// identifies changed rows without assuming that edits are confined to a trailing window.
    /// </summary>
    internal sealed class RankPrefixCache
    {
        private const int min_grid_size = 512;

        private double[]? oldTimes, oldLevels, oldWeights;
        private ConstantRankLedger? ledger;
        private readonly List<int> removals = new List<int>();
        private readonly List<int> additions = new List<int>();

        public double TotalMeasure => ledger?.TotalMeasure ?? 0;

        // The grid is a strictly increasing integer-time array produced by CornerGrid.
        // All three arrays are fresh immutable snapshots for each calculation.
        public bool TryPercentiles(double[] times, double[] levels, double[] weights, ReadOnlySpan<double> fractions, Span<double> values)
        {
            if (times.Length < min_grid_size)
            {
                clear();
                return false;
            }

            if (oldTimes == null)
            {
                remember(times, levels, weights);
                return false;
            }

            removals.Clear();
            additions.Clear();
            int dirty = 0;
            int a = 0;
            int b = 0;
            int dirtyLimit = Math.Max(32, times.Length / 8);

            // One merge of the old and new time grids. Zero-weight rows have
            // no rank contribution, including zero-weight nonfinite levels.
            while (a < oldTimes.Length || b < times.Length)
            {
                if (b == times.Length || (a < oldTimes.Length && oldTimes[a] < times[b]))
                {
                    if (oldWeights![a] != 0)
                    {
                        removals.Add(a);
                        dirty++;
                    }
                    a++;
                }
                else if (a == oldTimes.Length || times[b] < oldTimes[a])
                {
                    if (weights[b] != 0)
                    {
                        additions.Add(b);
                        dirty++;
                    }
                    b++;
                }
                else
                {
                    if (oldWeights![a] != weights[b] || (weights[b] != 0 && oldLevels![a] != levels[b]))
                    {
                        if (oldWeights[a] != 0)
                            removals.Add(a);
                        if (weights[b] != 0)
                            additions.Add(b);
                        dirty++;
                    }
                    a++;
                    b++;
                }

                if (dirty > dirtyLimit)
                {
                    ledger = null;
                    remember(times, levels, weights);
                    return false;
                }
            }

            if (ledger == null)
            {
                // A dense/unsupported prefix may have discarded the previous
                // ledger. Validate every current row when building a new tree.
                ledger = new ConstantRankLedger();
                for (int i = 0; i < times.Length; i++)
                {
                    if (!ledger.TryAdd(levels[i], weights[i]))
                    {
                        clear();
                        return false;
                    }
                }
            }
            else
            {
                // Previous rows in the retained ledger were validated. Remove
                // all changed old mass before adding the changed current rows.
                // Unchanged rows need no second validation or tree lookup.
                foreach (int i in removals)
                    ledger.Remove(oldLevels![i], oldWeights![i]);

                foreach (int i in additions)
                {
                    if (!ledger.TryAdd(levels[i], weights[i]))
                    {
                        clear();
                        return false;
                    }
                }
            }

            remember(times, levels, weights);
            for (int i = 0; i < fractions.Length; i++)
                values[i] = ledger.Percentile(fractions[i]);
            return true;
        }

        private void remember(double[] times, double[] levels, double[] weights)
        {
            oldTimes = times;
            oldLevels = levels;
            oldWeights = weights;
        }

        private void clear()
        {
            oldTimes = oldLevels = oldWeights = null;
            ledger = null;
            removals.Clear();
            additions.Clear();
        }
    }
}
