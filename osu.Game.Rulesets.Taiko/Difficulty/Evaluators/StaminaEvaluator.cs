// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Taiko.Difficulty.Preprocessing;
using osu.Game.Rulesets.Taiko.Objects;

namespace osu.Game.Rulesets.Taiko.Difficulty.Evaluators
{
    public static class StaminaEvaluator
    {
        /// <summary>
        /// Evaluates the minimum mechanical stamina required to play the current object. This is calculated using the
        /// maximum possible interval between two hits using the same key, by alternating available fingers for each colour.
        /// </summary>
        public static double EvaluateDifficultyOf(DifficultyHitObject current)
        {
            if (current.BaseObject is not Hit)
            {
                return 0.0;
            }

            const double base_strain = 0.5;
            var hit = (TaikoDifficultyHitObject)current;
            var previous = hit.Previous(1);

            if (previous == null)
                return base_strain;

            // Near a colour change only two fingers are available. Farther away, hands can
            // alternate on the same colour. Blend the two costs over 100 ms of play time.
            double sinceChange = hit.StartTime - (hit.ColourData.PreviousColourChange?.StartTime ?? double.NegativeInfinity);
            double untilChange = (hit.ColourData.NextColourChange?.StartTime ?? double.PositiveInfinity) - hit.StartTime;
            double distance = Math.Min(sinceChange, untilChange);

            if (distance <= 250)
                return base_strain + bonus(2);

            if (distance >= 350)
                return base_strain + bonus(8);

            double t = (distance - 250) / 100;
            double weight = t * t * (3 - 2 * t);
            return base_strain + (1 - weight) * bonus(2) + weight * bonus(8);

            double bonus(int fingers)
            {
                var previousMono = hit.PreviousMono(fingers - 1);
                if (previousMono == null)
                    return 0;

                return speedBonus(hit.StartTime - previousMono.StartTime) + 0.5 * speedBonus(hit.StartTime - previous.StartTime);
            }
        }

        /// <summary>
        /// Applies a speed bonus dependent on the time since the last hit performed using this finger.
        /// </summary>
        /// <param name="interval">The interval between the current and previous note hit using the same finger.</param>
        private static double speedBonus(double interval)
        {
            // Interval is capped at a very small value to prevent infinite values.
            interval = Math.Max(interval, 1);

            return 20 / interval;
        }
    }
}
