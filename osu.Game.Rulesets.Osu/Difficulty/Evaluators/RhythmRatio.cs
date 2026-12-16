// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Rulesets.Osu.Difficulty.Evaluators
{
    /// <summary>
    /// How far two gaps are from being whole multiples of each other, at the timing a player cannot tell apart from the mapped one.
    /// </summary>
    internal static class RhythmRatio
    {
        /// <summary>
        /// The distance of the ratio of the longer to the shorter gap from the nearest whole number,
        /// minimised over every pair of gaps within <paramref name="tolerance"/> of the given ones.
        /// </summary>
        /// <returns>A value between 0 (a whole multiple is within tolerance) and 0.5.</returns>
        public static double DistanceToMultiple(double a, double b, double tolerance)
        {
            double shorter = Math.Min(a, b);
            double longer = Math.Max(a, b);

            if (shorter <= tolerance)
                return 0;

            double low = (longer - tolerance) / (shorter + tolerance);
            double high = (longer + tolerance) / (shorter - tolerance);

            // Any whole number in the range is a multiple the player could be playing.
            if (Math.Ceiling(low) <= high)
                return 0;

            // Otherwise the range lies between two whole numbers, and the end nearer to one of them is closest.
            return Math.Min(distance(low), distance(high));
        }

        private static double distance(double ratio) => Math.Abs(ratio - Math.Round(ratio));
    }
}
