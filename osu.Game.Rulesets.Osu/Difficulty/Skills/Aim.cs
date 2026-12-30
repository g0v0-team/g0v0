// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators.Aim;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    /// <summary>
    /// Represents the skill required to correctly aim at every object in the map with a uniform CircleSize and normalized distances.
    /// </summary>
    public class Aim : StrainSkill, IAimSkill
    {
        public readonly bool IncludeSliders;

        bool IAimSkill.IncludeSliders => IncludeSliders;

        public Aim(Mod[] mods, bool includeSliders)
            : base(mods)
        {
            IncludeSliders = includeSliders;
        }

        private double movementCount;

        double IAimSkill.MovementCount => movementCount;

        double IAimSkill.CountTopWeightedStrains(double difficultyValue) => Math.Min(movementCount, CountTopWeightedStrains(difficultyValue));

        private double currentStrain;

        private readonly List<double> sliderStrains = new List<double>();

        private const double strain_decay_base = 0.2;
        private const double reduced_section_time = 4000;
        private const double reduced_strain_baseline = 0.727;

        protected override double StrainDecayBase => strain_decay_base;

        private double strainDecay(double ms) => DiffUtils.Pow(strain_decay_base, ms / 1000);

        protected override double StrainValueAt(DifficultyHitObject current)
        {
            if (Mods.Any(m => m is OsuModAutopilot))
                return 0;

            double decay = strainDecay(((OsuDifficultyHitObject)current).AdjustedDeltaTime);

            currentStrain *= decay;
            currentStrain += calculateAdjustedDifficulty(current) * (1 - decay);

            if (current.BaseObject is Slider)
                sliderStrains.Add(currentStrain);

            return currentStrain;
        }

        private double calculateAdjustedDifficulty(DifficultyHitObject current)
        {
            const double skill_multiplier_snap = 70.9;
            const double skill_multiplier_agility = 2.35;
            const double skill_multiplier_flow = 242.0;

            double snapDifficulty = SnapAimEvaluator.EvaluateDifficultyOf(current, IncludeSliders) * skill_multiplier_snap;
            double agilityDifficulty = AgilityEvaluator.EvaluateDifficultyOf(current, IncludeSliders) * skill_multiplier_agility;
            double flowDifficulty = FlowAimEvaluator.EvaluateDifficultyOf(current, IncludeSliders) * skill_multiplier_flow;

            double totalDifficulty = calculateTotalValue(snapDifficulty, agilityDifficulty, flowDifficulty, ((OsuDifficultyHitObject)current).TouchDirectFactor);

            var hit = (OsuDifficultyHitObject)current;
            double movement = Mods.Any(m => m is OsuModRelax) ? hit.RelaxMovementFactor(IncludeSliders) : hit.AimMovementFactor(IncludeSliders);
            double jump = totalDifficulty * movement;
            double distance = IncludeSliders ? Math.Max(hit.AimJumpDistance, hit.AimTravelDistance) : hit.JumpDistance;
            double lengthWeight = movement * DiffUtils.Smootherstep(distance, 0, OsuDifficultyHitObject.NORMALISED_RADIUS / 2.0);

            if (hit.OverlapFlow is double flow)
            {
                double tracking = flow * skill_multiplier_flow;
                jump = hit.ApplyOverlapFlow(jump, totalDifficulty, tracking);
                lengthWeight = hit.ApplyOverlapFlow(lengthWeight, 1, flow);
            }

            movementCount += lengthWeight;
            totalDifficulty = jump;

            if (Mods.Any(m => m is OsuModMagnetised))
            {
                float magnetisedStrength = Mods.OfType<OsuModMagnetised>().First().AttractionStrength.Value;
                totalDifficulty *= 1.0 - magnetisedStrength;
            }

            totalDifficulty *= 0.985 + DiffUtils.Pow(Math.Max(0, ((OsuDifficultyHitObject)current).OverallDifficulty), 2) / 4000;
            totalDifficulty = hit.CompressLowPrecisionStrain(totalDifficulty);

            return totalDifficulty;
        }

        private double calculateTotalValue(double snapDifficulty, double agilityDifficulty, double flowDifficulty, double touchDirectFactor)
        {
            const double skill_multiplier_total = 1.12;
            const double combined_snap_norm_exponent = 1.2;

            // We compare flow to combined snap and agility because snap by itself doesn't have enough difficulty to be above flow on streams
            // Agility on the other hand is supposed to measure the rate of cursor velocity changes while snapping
            // So snapping every circle on a stream requires an enormous amount of agility at which point it's easier to flow
            double combinedSnapDifficulty = DiffUtils.Norm(combined_snap_norm_exponent, snapDifficulty, agilityDifficulty);

            double pSnap = calculateSnapFlowProbability(flowDifficulty / combinedSnapDifficulty);
            double pFlow = 1 - pSnap;

            bool touchModel = TouchModel.AppliesTo(Mods);

            if (Mods.Any(m => m is OsuModTouchDevice) && !touchModel)
            {
                // we don't adjust agility here since agility represents TD difficulty in a decent enough way
                snapDifficulty = DiffUtils.Pow(snapDifficulty, 0.89);
                combinedSnapDifficulty = DiffUtils.Norm(combined_snap_norm_exponent, snapDifficulty, agilityDifficulty);
            }

            if (Mods.Any(m => m is OsuModRelax))
            {
                combinedSnapDifficulty *= 0.75;
                flowDifficulty *= 0.6;
            }

            double totalDifficulty = combinedSnapDifficulty * pSnap + flowDifficulty * pFlow;

            // On a touch device a jump can also be tapped directly by whichever finger is free.
            // Only jumps that two fingers reach more easily than the cursor are tapped directly; streams and flow stay dragged.
            if (touchModel)
            {
                double directDifficulty = DiffUtils.Norm(combined_snap_norm_exponent, snapDifficulty, agilityDifficulty) * Math.Pow(touchDirectFactor, TouchModel.DIRECT_EXPONENT);
                totalDifficulty -= TouchModel.DirectShare(touchDirectFactor) * Math.Max(0, totalDifficulty - directDifficulty);
            }

            double totalStrain = totalDifficulty * skill_multiplier_total;

            return totalStrain;
        }

        // A function that turns the ratio of snap : flow into the probability of snapping/flowing
        // It has the constraints:
        // P(snap) + P(flow) = 1 (the object is always either snapped or flowed)
        // P(snap) = f(snap/flow), P(flow) = f(flow/snap) (ie snap and flow are symmetric and reversible)
        // Therefore: f(x) + f(1/x) = 1
        // 0 <= f(x) <= 1 (cannot have negative or greater than 100% probability of snapping or flowing)
        // This logistic function is a solution, which fits nicely with the general idea of interpolation and provides a tuneable constant
        private static double calculateSnapFlowProbability(double ratio)
        {
            const double k = 7.27;

            if (ratio == 0)
                return 0;

            if (double.IsNaN(ratio))
                return 1;

            return DiffUtils.Logistic(-k * Math.Log(ratio));
        }

        public double GetDifficultSliders()
        {
            if (sliderStrains.Count == 0)
                return 0;

            double maxSliderStrain = sliderStrains.Max();

            if (maxSliderStrain == 0)
                return 0;

            return sliderStrains.Sum(strain => DiffUtils.Logistic(strain / maxSliderStrain, 0.5, 12.0));
        }

        public double CountTopWeightedSliders(double difficultyValue) => CountTopWeightedSliders(sliderStrains, difficultyValue);

        /// <summary>
        /// A continuous weighted sum of the sorted strains, with the highest 4000 ms reduced to account for extreme difficulty spikes.
        /// </summary>
        /// <remarks>
        /// Each strain peak counts for 400 ms after its object, and after that the strain as it decays. Rather than cutting that
        /// into sections at the objects, which made the result jump when one object passed another's peak or section end,
        /// the sum is taken over the time spent above every level. It does not depend on where the map is in time.
        /// </remarks>
        public override double DifficultyValue() => ReducedWeightedSum(reduced_section_time, reduced_strain_baseline);
    }
}
