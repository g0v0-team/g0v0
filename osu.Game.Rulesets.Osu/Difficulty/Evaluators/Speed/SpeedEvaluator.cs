// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Difficulty.Evaluators.Speed
{
    public static class SpeedEvaluator
    {
        /// <summary>
        /// Evaluates the difficulty of tapping the current object, based on:
        /// <list type="bullet">
        /// <item><description>time between pressing the previous and current object,</description></item>
        /// <item><description>and how easily they can be cheesed.</description></item>
        /// </list>
        /// </summary>
        public static double EvaluateDifficultyOf(DifficultyHitObject current)
        {
            if (current.BaseObject is Spinner)
                return 0;

            const double min_speed_bonus = 200; // 200 BPM 1/4th
            const double speed_balancing_factor = 40;

            var osuCurrObj = (OsuDifficultyHitObject)current;

            double strainTime = osuCurrObj.AdjustedDeltaTime;
            var next = (OsuDifficultyHitObject?)osuCurrObj.Next();
            double doubleTapFeasibility = next?.BaseObject is not Spinner ? osuCurrObj.CalculateDoubleTapFeasibility(next) : 0;

            // A short/long pair which can share a tap action is governed by its two-note cycle,
            // not the shortest interval alone.
            if (next != null && doubleTapFeasibility > 0)
            {
                double pairInterval = Math.Max(strainTime, (osuCurrObj.AdjustedDeltaTime + next.AdjustedDeltaTime) / 2);
                strainTime = double.Lerp(strainTime, pairInterval, doubleTapFeasibility);
            }

            // Cap deltatime to the OD 300 hitwindow.
            // 0.93 is derived from making sure 260bpm OD8 streams aren't nerfed harshly, whilst 0.92 limits the effect of the cap.
            strainTime /= Math.Clamp((strainTime / osuCurrObj.HitWindowGreat) / 0.93, 0.92, 1);

            // speedBonus will be 0.0 for BPM < 200
            double speedBonus = 0.0;

            // Add additional scaling bonus for streams/bursts higher than 200bpm
            if (DiffUtils.MillisecondsToBPM(strainTime) > min_speed_bonus)
                speedBonus = 0.75 * DiffUtils.Pow((DiffUtils.BPMToMilliseconds(min_speed_bonus) - strainTime) / speed_balancing_factor, 2);

            // Base difficulty with all bonuses
            double speedDifficulty = (1 + speedBonus) * 1000 / strainTime;

            speedDifficulty *= highBpmBonus(osuCurrObj.AdjustedDeltaTime);

            // Apply penalty if there's doubletappable doubles
            return speedDifficulty * (1 - doubleTapFeasibility);
        }

        private static double highBpmBonus(double ms) => 1 / (1 - DiffUtils.Pow(0.3, ms / 1000));
    }
}
