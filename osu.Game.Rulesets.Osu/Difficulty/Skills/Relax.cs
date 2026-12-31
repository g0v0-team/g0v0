// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Utils;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    /// <summary>
    /// Represents the skill required to aim patterns when the Relax mod is enabled.
    /// </summary>
    public class Relax : StrainSkill, IAimSkill
    {
        public readonly bool IncludeSliders;

        bool IAimSkill.IncludeSliders => IncludeSliders;

        double IAimSkill.CountTopWeightedSliders(double difficultyValue) => CountTopWeightedSliders(sliderStrains, difficultyValue);

        // Decaying strain can persist through a stack. It cannot make more objects
        // difficult than the number of transitions requiring movement.
        double IAimSkill.CountTopWeightedStrains(double difficultyValue) => Math.Min(movementCount, CountTopWeightedStrains(difficultyValue));

        /// <summary>
        /// The number of transitions requiring cursor movement, each weighted by how much it requires.
        /// </summary>
        double IAimSkill.MovementCount => movementCount;

        public Relax(Mod[] mods, bool includeSliders)
            : base(mods)
        {
            IncludeSliders = includeSliders;
            trackWindDown = includeSliders && mods.Any(m => m is ModWindDown);
        }

        // Relax taps by itself, so rhythm complexity no longer multiplies its aim.
        // Scaled up to keep the total performance of ranked maps, which rhythm had raised.
        private const double skill_multiplier = 24.16 * 1.041;
        private const double strain_decay_base = 0.15;

        protected override double StrainDecayBase => strain_decay_base;

        /// <summary>
        /// The number of sections with the highest strains, which the peak strain reductions will apply to.
        /// This is done in order to decrease their impact on the overall difficulty of the map for this skill.
        /// </summary>
        protected virtual int ReducedSectionCount => 10;

        /// <summary>
        /// The baseline multiplier applied to the section with the biggest strain.
        /// </summary>
        protected virtual double ReducedStrainBaseline => 0.75;

        private double currentStrain;
        private double movementCount;

        private readonly bool trackWindDown;
        private double windDownWeight;
        private double windDownBonusWeight;

        internal double? WindDownBonusFraction => windDownWeight > 0 ? Math.Clamp(windDownBonusWeight / windDownWeight, 0, 1) : null;

        // The normal-rate aim bonus fades smoothly between 1x and 1.5x.
        internal static double RateBonusFraction(double rate) => 1 - DiffUtils.Smootherstep(rate, 1, 1.5);

        private readonly List<double> sliderStrains = new List<double>();

        private double strainDecay(double ms) => Math.Pow(strain_decay_base, ms / 1000);

        protected override double StrainValueAt(DifficultyHitObject current)
        {
            var osuCurrent = (OsuDifficultyHitObject)current;

            double difficulty = RelaxAimEvaluator.EvaluateDifficultyOf(osuCurrent, IncludeSliders);
            double jumpMovement = osuCurrent.RelaxMovementFactor(IncludeSliders);
            movementCount += osuCurrent.OverlapFlow.HasValue
                ? jumpMovement + (Math.Min(1, difficulty) - jumpMovement) * osuCurrent.OverlapFlowWeight
                : jumpMovement;
            double decay = strainDecay(osuCurrent.DeltaTime);
            double addition = difficulty * skill_multiplier;
            double delta = 1 - decay;

            if (addition > 0)
                addition = delta > 1e-12 ? osuCurrent.CompressLowPrecisionStrain(addition / delta) * delta : (1 - osuCurrent.LowPrecisionCompression) * addition;

            currentStrain *= decay;

            if (trackWindDown && addition > 0)
            {
                // Weight the local bonus by the increase in squared aim strain. A slow
                // tail with no further movement cannot earn a bonus for earlier jumps.
                double weight = addition * (2 * currentStrain + addition);
                windDownWeight += weight;
                windDownBonusWeight += weight * RateBonusFraction(current.ClockRate);
            }

            currentStrain += addition;

            if (current.BaseObject is Slider)
                sliderStrains.Add(currentStrain);

            return currentStrain;
        }

        /// <summary>
        /// Brings the mean rating of ranked maps back to that of the fixed 400 ms sections this replaces. Those reduced
        /// the top sections and then sorted again, which on even maps moved the reduced sections out of the weighted top.
        /// </summary>
        private const double layer_cake_calibration = 1.0168;

        /// <summary>
        /// The weighted sum of sorted section peaks, averaged over every placement of the sections.
        /// </summary>
        /// <remarks>
        /// Sections keep their weights by rank, including the reduction of the top sections, interpolated between ranks.
        /// </remarks>
        public override double DifficultyValue() => layer_cake_calibration * WeightedSum(rankWeight);

        private double rankWeight(int rank)
        {
            double weight = Math.Pow(DecayWeight, rank);
            if (rank < ReducedSectionCount)
                weight *= Interpolation.Lerp(ReducedStrainBaseline, 1.0, Math.Log10(Interpolation.Lerp(1, 10, Math.Clamp((float)rank / ReducedSectionCount, 0, 1))));
            return weight;
        }

        public double GetDifficultSliders()
        {
            if (sliderStrains.Count == 0)
                return 0;

            double maxSliderStrain = sliderStrains.Max();
            if (maxSliderStrain == 0)
                return 0;

            return sliderStrains.Sum(strain => 1.0 / (1.0 + Math.Exp(-(strain / maxSliderStrain * 12.0 - 6.0))));
        }
    }
}
