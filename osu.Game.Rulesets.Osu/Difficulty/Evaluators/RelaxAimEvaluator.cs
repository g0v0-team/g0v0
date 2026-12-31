// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Difficulty.Evaluators
{
    public static class RelaxAimEvaluator
    {
        private const double wide_angle_multiplier = 1.5;
        private const double acute_angle_multiplier = 2.6;
        private const double slider_multiplier = 1.5;
        private const double velocity_change_multiplier = 1.2;
        private const double wiggle_multiplier = 1.02;

        public static double EvaluateDifficultyOf(OsuDifficultyHitObject current, bool withSliderTravelDistance)
        {
            if (current.BaseObject is Spinner || current.Index <= 1)
                return 0;

            if (current.Previous(0) is not OsuDifficultyHitObject last || current.Previous(1) is not OsuDifficultyHitObject lastLast || last.BaseObject is Spinner)
                return 0;

            // Compare following the moving intersection with jumping directly
            // between centres. The latter must use the original circle size.
            double movement = current.RelaxMovementFactor(withSliderTravelDistance);
            double trackingMovement = current.OverlapFlow.HasValue
                ? DiffUtils.Smootherstep(current.RelaxGap, 0, OsuDifficultyHitObject.MIN_DELTA_TIME)
                : 0;
            if (movement == 0 && trackingMovement == 0)
                return 0;

            const int radius = OsuDifficultyHitObject.NORMALISED_RADIUS;
            const int diameter = OsuDifficultyHitObject.NORMALISED_DIAMETER;

            // Calculate the velocity to the current hitobject, which starts
            // with a base distance / time assuming the last object is a hitcircle.
            // A slider Relax tracks from a single point leaves the cursor at its head.
            double currDistance = withSliderTravelDistance ? current.RelaxLazyJumpDistance : current.JumpDistance;
            double prevDistance = withSliderTravelDistance ? last.RelaxLazyJumpDistance : last.JumpDistance;
            double currVelocity = currDistance / current.RelaxDeltaTime;

            // But if the last object is a slider, then we extend the travel velocity through the slider into the current object.
            // A slider interrupted by the next object must be cut short; its travel
            // cannot also be followed by an instant jump. Nor does a slider that
            // can be tracked without moving add any travel.
            if (withSliderTravelDistance && last.RelaxFollowsSlider)
            {
                // Tracking and the following jump are sequential movements; never sum their peak speeds.
                double combinedTime = Math.Max(current.RelaxDeltaTime, last.TravelTime + current.RelaxMinimumJumpTime);
                double peak = Math.Max(last.RelaxTravelDistance / last.TravelTime, current.RelaxMinimumJumpDistance / current.RelaxMinimumJumpTime);
                double average = (last.RelaxTravelDistance + current.RelaxMinimumJumpDistance) / combinedTime;
                currVelocity = Math.Max(currVelocity, double.Lerp(peak, average, last.SliderBurstWeight(combinedTime)));
            }

            // As above, do the same for the previous hitobject.
            double prevVelocity = prevDistance / last.RelaxDeltaTime;

            if (withSliderTravelDistance && lastLast.RelaxFollowsSlider)
            {
                double combinedTime = Math.Max(last.RelaxDeltaTime, lastLast.TravelTime + last.RelaxMinimumJumpTime);
                double peak = Math.Max(lastLast.RelaxTravelDistance / lastLast.TravelTime, last.RelaxMinimumJumpDistance / last.RelaxMinimumJumpTime);
                double average = (lastLast.RelaxTravelDistance + last.RelaxMinimumJumpDistance) / combinedTime;
                prevVelocity = Math.Max(prevVelocity, double.Lerp(peak, average, lastLast.SliderBurstWeight(combinedTime)));
            }

            double wideAngleBonus = 0;
            double acuteAngleBonus = 0;
            double sliderBonus = 0;
            double velocityChangeBonus = 0;
            double wiggleBonus = 0;

            // Start strain with regular velocity.
            double aimStrain = currVelocity;

            // R* Penalize overall stream aim. Fittings: [(100, 0.92), (300, 0.98)] linear function.
            double streamNerf = currDistance * 0.0006 + 0.86;
            aimStrain *= Math.Clamp(streamNerf, 0.92, 0.98);

            // An angle with a zero-length leg has no direction, so it gets no bonus.
            if (current.Angle is double currAngle
                && last.HasAnglePoints)
            {
                double angleBonus = Math.Min(currVelocity, prevVelocity) * OsuDifficultyHitObject.AngleRhythmWeight(current.RelaxDeltaTime, last.RelaxDeltaTime);
                // The slider velocity is already paid above. Reversing along a slider at
                // a stationary head is not an additional angle between two jumps.
                angleBonus *= current.AngleCertainty * DiffUtils.Smootherstep(Math.Min(current.JumpDistance, last.JumpDistance), 0, radius);

                wideAngleBonus = calcWideAngleBonus(currAngle);
                acuteAngleBonus = calcAcuteAngleBonus(currAngle);

                // Penalize angle repetition. A previous angle without a direction repeats any angle.
                double lastAngle = last.Angle ?? currAngle;
                wideAngleBonus *= 1 - Math.Min(wideAngleBonus, DiffUtils.Pow(calcWideAngleBonus(lastAngle), 3));
                acuteAngleBonus *= 0.08 + 0.92 * (1 - Math.Min(acuteAngleBonus, DiffUtils.Pow(calcAcuteAngleBonus(lastAngle), 3)));

                // Apply wiggle bonus for jumps that are [radius, 3*diameter] in distance, with < 110 angle. It needs the previous angle too.
                if (last.Angle != null)
                {
                    wiggleBonus = angleBonus
                                  * DiffUtils.Smootherstep(currDistance, radius, diameter)
                                  * DiffUtils.Pow(DiffUtils.ReverseLerp(currDistance, diameter * 3, diameter), 1.8)
                                  * DiffUtils.Smootherstep(currAngle, double.DegreesToRadians(110), double.DegreesToRadians(60))
                                  * DiffUtils.Smootherstep(prevDistance, radius, diameter)
                                  * DiffUtils.Pow(DiffUtils.ReverseLerp(prevDistance, diameter * 3, diameter), 1.8)
                                  * DiffUtils.Smootherstep(lastAngle, double.DegreesToRadians(110), double.DegreesToRadians(60));
                }

                // R* Nerf strain time for above 300 1/2 fast objects smoothly.
                const double nerf_base = 1.07;
                double nerfAdjustedDeltaTime = current.RelaxDeltaTime
                                               * DiffUtils.Pow(nerf_base, DiffUtils.Smootherstep(DiffUtils.MillisecondsToBPM(current.RelaxDeltaTime, 2), 300, 400));

                // Apply full wide angle bonus for distance more than one diameter.
                wideAngleBonus *= angleBonus * DiffUtils.Smootherstep(currDistance, 0, diameter);

                // Apply acute angle bonus for BPM above 300 1/2 and distance more than one diameter.
                acuteAngleBonus *= angleBonus
                                   * DiffUtils.Smootherstep(DiffUtils.MillisecondsToBPM(nerfAdjustedDeltaTime, 2), 300, 400)
                                   * DiffUtils.Smootherstep(currDistance, diameter, diameter * 2);

                // R* Penalize wide angles if their distances are quite small (consider as wide angle stream).
                double wideStreamNerf = currDistance * 0.007 - 1.3;
                wideAngleBonus *= Math.Clamp(wideStreamNerf, 0, 1);
            }

            if (Math.Max(prevVelocity, currVelocity) != 0)
            {
                prevVelocity = (prevDistance + (withSliderTravelDistance ? lastLast.RelaxTravelDistance : 0)) / last.RelaxDeltaTime;
                currVelocity = (currDistance + (withSliderTravelDistance ? last.RelaxTravelDistance : 0)) / current.RelaxDeltaTime;

                double distRatioBase = Math.Sin(Math.PI / 2 * Math.Abs(prevVelocity - currVelocity) / Math.Max(prevVelocity, currVelocity));
                double distRatio = DiffUtils.Pow(distRatioBase, 2);

                double overlapVelocityBuff = Math.Min(diameter * 1.25 / Math.Min(current.RelaxDeltaTime, last.RelaxDeltaTime), Math.Abs(prevVelocity - currVelocity));

                velocityChangeBonus = overlapVelocityBuff * distRatio;

                double bonusBase = Math.Min(current.RelaxDeltaTime, last.RelaxDeltaTime) / Math.Max(current.RelaxDeltaTime, last.RelaxDeltaTime);
                velocityChangeBonus *= DiffUtils.Pow(bonusBase, 2) * (1 - Math.Max(current.StationaryTapPairFactor, last.StationaryTapPairFactor));
            }

            if (last.RelaxFollowsSlider)
                sliderBonus = last.EffectiveSliderVelocity(last.RelaxTravelDistance, current.RelaxDeltaTime);

            aimStrain += wiggleBonus * wiggle_multiplier;

            // Add in acute angle bonus or wide angle bonus + velocity change bonus, whichever is larger.
            aimStrain += Math.Max(acuteAngleBonus * acute_angle_multiplier, wideAngleBonus * wide_angle_multiplier + velocityChangeBonus * velocity_change_multiplier);

            if (withSliderTravelDistance)
                aimStrain += sliderBonus * slider_multiplier;

            double jump = aimStrain * movement;
            if (current.OverlapFlow is not double flow)
                return jump;

            return current.ApplyOverlapFlow(jump, aimStrain * trackingMovement, flow);
        }

        private static double calcWideAngleBonus(double angle) => DiffUtils.Smoothstep(angle, double.DegreesToRadians(40), double.DegreesToRadians(140));

        private static double calcAcuteAngleBonus(double angle) => DiffUtils.Smoothstep(angle, double.DegreesToRadians(140), double.DegreesToRadians(40));
    }
}
