// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Difficulty.Evaluators.Aim
{
    public static class AgilityEvaluator
    {
        /// <summary>
        /// Evaluates the difficulty of fast aiming
        /// </summary>
        public static double EvaluateDifficultyOf(DifficultyHitObject current) => EvaluateDifficultyOf(current, true);

        internal static double EvaluateDifficultyOf(DifficultyHitObject current, bool includeSliders)
        {
            if (current.BaseObject is Spinner)
                return 0;

            const double distance_cap = OsuDifficultyHitObject.NORMALISED_DIAMETER * 1.2; // 1.2 circles distance between centers

            var osuCurrObj = (OsuDifficultyHitObject)current;
            var osuPrevObj = current.Index > 0 ? (OsuDifficultyHitObject)current.Previous() : null;

            double previousTravel = 0;

            if (includeSliders && osuPrevObj?.BaseObject is Slider)
            {
                double sliderTravelVelocity = osuPrevObj.EffectiveSliderVelocity(osuPrevObj.AimLazyTravelDistance, osuCurrObj.AdjustedDeltaTime);
                previousTravel = Math.Min(osuPrevObj.AimLazyTravelDistance, sliderTravelVelocity * osuCurrObj.AdjustedDeltaTime);
            }

            double distance = includeSliders
                ? previousTravel + osuCurrObj.AimJumpDistance
                : osuCurrObj.JumpDistance;

            double distanceScaled = Math.Min(distance, distance_cap) / distance_cap;

            double agilityDifficulty = distanceScaled * 1000 / osuCurrObj.AdjustedDeltaTime;

            agilityDifficulty *= DiffUtils.Pow(osuCurrObj.SmallCircleBonus, 1.5);

            agilityDifficulty *= highBpmBonus(osuCurrObj.AdjustedDeltaTime);

            return agilityDifficulty;
        }

        private static double highBpmBonus(double ms) => 1 / (1 - DiffUtils.Pow(0.2, ms / 1000));
    }
}
