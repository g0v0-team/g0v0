// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    /// <summary>
    /// Represents the skill required to memorise and hit every object in a map with the Flashlight mod enabled.
    /// </summary>
    public class Flashlight : StrainSkill
    {
        private readonly int totalObjects;

        public Flashlight(Mod[] mods, int totalObjects)
            : base(mods)
        {
            this.totalObjects = totalObjects;
        }

        private double currentStrain;

        private const double strain_decay_base = 0.15;

        protected override double StrainDecayBase => strain_decay_base;

        private double strainDecay(double ms) => DiffUtils.Pow(strain_decay_base, ms / 1000);

        protected override double StrainValueAt(DifficultyHitObject current)
        {
            const double skill_multiplier = 0.058;

            if (!Mods.Any(m => m is OsuModFlashlight))
                return 0;

            currentStrain *= strainDecay(current.DeltaTime);
            currentStrain += calculateAdjustedDifficulty(current) * skill_multiplier;

            return currentStrain;
        }

        private double calculateAdjustedDifficulty(DifficultyHitObject current)
        {
            double difficulty = FlashlightEvaluator.EvaluateDifficultyOf(current, Mods);

            // Without Relax, the touch model replaces the flat Touch Device nerf.
            if (Mods.Any(m => m is OsuModTouchDevice) && !TouchModel.AppliesTo(Mods))
                difficulty = DiffUtils.Pow(difficulty, 0.9);

            if (Mods.Any(m => m is OsuModMagnetised))
            {
                float magnetisedStrength = Mods.OfType<OsuModMagnetised>().First().AttractionStrength.Value;
                difficulty *= 1.0 - magnetisedStrength;
            }

            if (Mods.Any(m => m is OsuModDeflate))
            {
                float deflateInitialScale = Mods.OfType<OsuModDeflate>().First().StartScale.Value;
                difficulty *= Math.Clamp(DiffUtils.ReverseLerp(deflateInitialScale, 11, 1), 0.1, 1);
            }

            if (Mods.Any(m => m is OsuModRelax))
                difficulty *= 0.7 * ((OsuDifficultyHitObject)current).RelaxMovementFactor();
            else
                difficulty *= ((OsuDifficultyHitObject)current).AimMovementFactor(true);

            if (Mods.Any(m => m is OsuModAutopilot))
                difficulty *= 0.4;

            difficulty *= 0.985 + DiffUtils.Pow(Math.Max(0, ((OsuDifficultyHitObject)current).OverallDifficulty), 2) / 4000;

            return difficulty;
        }

        public override double DifficultyValue() => DifficultyValue(totalObjects);

        internal double DifficultyValue(double movementCount)
        {
            // The sum of section peaks averaged over every alignment of the sections, so that it
            // does not depend on where the map's objects fall against absolute time.
            double sum = AverageSum();

            // Account for shorter maps having a higher ratio of 0 combo/100 combo flashlight radius.
            // Staying on one stack does not require memorising additional positions.
            double targets = Math.Min(totalObjects, 1 + movementCount);
            sum *= 0.7 + 0.1 * Math.Min(1.0, targets / 200.0) +
                   (targets > 200 ? 0.2 * Math.Min(1.0, (targets - 200) / 200.0) : 0.0);

            return sum;
        }

        public static double DifficultyToPerformance(double difficulty) => 25 * DiffUtils.Pow(difficulty, 2);
    }
}
