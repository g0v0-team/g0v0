// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Rulesets.Mania.Difficulty.Calculators
{
    /// <summary>
    /// Reuses a pointwise result only when the time and every binary64 input
    /// are identical to the last evaluated prefix. The input grids may differ.
    /// Their sorted order allows a single merge cursor.
    /// </summary>
    internal sealed class CornerPointCache
    {
        private double[]? times;
        private double[][]? first;
        private double[][]? second;
        private double[]? result;

        public bool TryReuse(double time, int index, double[][] inputs, double[][]? other, ref int cursor, out double value)
        {
            value = 0;
            if (times == null || first!.Length != inputs.Length || (second == null) != (other == null)
                || (second?.Length ?? 0) != (other?.Length ?? 0))
                return false;

            while (cursor < times.Length && times[cursor] < time)
                cursor++;
            if (cursor == times.Length || times[cursor] != time)
                return false;

            if (!sameAt(first, inputs, cursor, index))
                return false;
            if (other != null && !sameAt(second!, other, cursor, index))
                return false;

            value = result![cursor];
            return true;
        }

        private static bool sameAt(double[][] a, double[][] b, int oldIndex, int newIndex)
        {
            for (int k = 0; k < a.Length; k++)
            {
                if (BitConverter.DoubleToInt64Bits(a[k][oldIndex]) != BitConverter.DoubleToInt64Bits(b[k][newIndex]))
                    return false;
            }
            return true;
        }

        // All arrays are immutable snapshots owned by this calculation.
        public void Capture(double[] grid, double[][] inputs, double[][]? other, double[] values)
        {
            times = grid;
            first = inputs;
            second = other;
            result = values;
        }
    }
}
