// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    public class OsuPerformanceCalculator : PerformanceCalculator
    {
        public const double PERFORMANCE_BASE_MULTIPLIER = 1.12; // This is being adjusted to keep the final pp value scaled around what it used to be when changing things.
        public const double PERFORMANCE_NORM_EXPONENT = 1.1;

        public static double DifficultyToPerformance(double difficulty) => 4.0 * DiffUtils.Pow(difficulty, 3);

        public OsuPerformanceCalculator()
            : base(new OsuRuleset())
        {
        }

        private protected virtual bool UseRelaxSkill => false;

        protected override PerformanceAttributes CreatePerformanceAttributes(IScoreInfo score, Mod[] mods, DifficultyAttributes attributes)
        {
            // Each calculation owns its scoring state, including the perfect scores used by thinning.
            OsuPerformanceAttributes rate(IScoreInfo play, OsuDifficultyAttributes difficulty)
                => new OsuPerformanceCalculation(play, mods, difficulty, UseRelaxSkill).Calculate();

            var osuAttributes = (OsuDifficultyAttributes)attributes;
            var full = rate(score, osuAttributes);
            return mods.Any(m => m is OsuModRelax) ? full : OsuThinning.Apply(score, osuAttributes, full, rate);
        }

        internal static double EstimateExtraSliderBreaks(int imperfectHits, double effectiveMisses, double sliderFactor, int combo, int maxCombo)
        {
            if (maxCombo <= 0 || effectiveMisses <= 1 || effectiveMisses >= imperfectHits)
                return 0;

            // A 50 becoming a miss must not shrink the pool of possible breaks.
            // Stop x * (imperfectHits + 4.5 - x) at its vertex so losing combo cannot reduce the penalty.
            double x = Math.Clamp(effectiveMisses * sliderFactor, 0, (imperfectHits + 4.5) / 2);
            double adjustment = Math.Min(1, (imperfectHits + 4.5 - x) / (imperfectHits + 4.0));
            double extra = x * adjustment * DiffUtils.Smoothstep(effectiveMisses, 1, 2)
                           * DiffUtils.Logistic(1 - (double)combo / maxCombo, 0.33, 15);

            // Only the remaining imperfect judgements can account for additional breaks.
            return Math.Min(extra, imperfectHits - effectiveMisses);
        }

        // Assign mistakes to speed notes first with a fixed population denominator so losing
        // accuracy (Ok -> Meh/Miss) cannot improve estimated timing precision. Cap the truncated
        // deviation at the uniform Ok limit, keep misses in the Meh bucket, and blend with lambda = 0.5.
        internal static double? CalculateSpeedDeviation(double speedNoteCount, int totalHits, int countOk, int countMeh, int countMiss,
                                                        double greatHitWindow, double okHitWindow, double mehHitWindow)
        {
            if (totalHits <= countMiss || greatHitWindow <= 0 || okHitWindow <= 0 || mehHitWindow <= 0)
                return null;

            speedNoteCount += (totalHits - speedNoteCount) * 0.1;
            double relevantCountMeh = Math.Min(countMeh + countMiss, speedNoteCount);
            double relevantCountOk = Math.Min(countOk, speedNoteCount - relevantCountMeh);
            double relevantCountGreat = Math.Max(0, speedNoteCount - relevantCountMeh - relevantCountOk);

            double totalPopulation = relevantCountGreat + relevantCountOk + relevantCountMeh;
            if (totalPopulation <= 0)
                return null;

            // Keep the denominator fixed at the full speed population so downgrades never inflate p.
            double n = Math.Max(1, totalPopulation);
            double p = relevantCountGreat / n;

            // 99% critical value for the normal distribution (one-tailed).
            const double z = 2.32634787404;

            // We can be 99% confident that the population proportion is at least this value.
            double pLowerBound = Math.Min(p, (n * p + z * z / 2) / (n + z * z) - z / (n + z * z) * Math.Sqrt(n * p * (1 - p) + z * z / 4));

            double okUniformDeviation = okHitWindow / Math.Sqrt(3);
            double deviation = okUniformDeviation;

            // Tested max precision for the deviation calculation.
            if (pLowerBound > 0.01)
            {
                // Compute deviation assuming greats and oks are normally distributed.
                deviation = greatHitWindow / (DiffUtils.SQRT2 * DiffUtils.ErfInv(pLowerBound));

                // Subtract the deviation provided by tails that land outside the ok hit window from the deviation computed above.
                // This is equivalent to calculating the deviation of a normal distribution truncated at +-okHitWindow.
                double okHitWindowTailAmount = Math.Sqrt(2 / Math.PI) * okHitWindow * Math.Exp(-0.5 * DiffUtils.Pow(okHitWindow / deviation, 2))
                                               / (deviation * DiffUtils.Erf(okHitWindow / (DiffUtils.SQRT2 * deviation)));

                if (double.IsFinite(okHitWindowTailAmount) && okHitWindowTailAmount < 1)
                    deviation *= Math.Sqrt(1 - okHitWindowTailAmount);
                else
                    deviation = okUniformDeviation;
            }

            if (!double.IsFinite(deviation) || deviation > okUniformDeviation)
                deviation = okUniformDeviation;

            // Compute and add the variance for mehs, assuming that they are uniformly distributed.
            double mehVariance = (mehHitWindow * mehHitWindow + okHitWindow * mehHitWindow + okHitWindow * okHitWindow) / 3;

            double weightedLow = 0.5 * relevantCountMeh;
            deviation = Math.Sqrt(((totalPopulation - weightedLow) * DiffUtils.Pow(deviation, 2) + weightedLow * mehVariance) / totalPopulation);

            return deviation;
        }

        /// <summary>
        /// Below this accuracy, total pp falls steeply (see <see cref="AccuracyCurveMultiplier"/>).
        /// </summary>
        public const double ACCURACY_CURVE_START = 0.6;

        public const double ACCURACY_CURVE_EXPONENT = 4;

        /// <summary>
        /// Scales total pp by (accuracy / <see cref="ACCURACY_CURVE_START"/>)^<see cref="ACCURACY_CURVE_EXPONENT"/> below that accuracy.
        /// A score that hits so little of a map is not a play of it, however hard the map is. Not applied to Relax.
        /// </summary>
        public static double AccuracyCurveMultiplier(double accuracy)
            => accuracy >= ACCURACY_CURVE_START ? 1 : Math.Pow(Math.Max(0, accuracy) / ACCURACY_CURVE_START, ACCURACY_CURVE_EXPONENT);

        internal static BeatmapDifficulty GetModdedDifficulty(IScoreInfo score, Mod[] mods)
        {
            var difficulty = new BeatmapDifficulty(score.Beatmap!.Difficulty);

            foreach (var mod in mods.OfType<IApplicableToDifficulty>())
            {
                var applicable = mod is OsuModDifficultyAdjust adjust ? OsuDifficultyCalculator.CreateDifficultyAdjust(adjust) : mod;
                applicable.ApplyToDifficulty(difficulty);
            }

            return difficulty;
        }

        internal static double CalculateRateAdjustedApproachRate(double approachRate, double clockRate)
        {
            double preempt = IBeatmapDifficultyInfo.DifficultyRange(approachRate, OsuHitObject.PREEMPT_MAX, OsuHitObject.PREEMPT_MID, OsuHitObject.PREEMPT_MIN) / clockRate;
            return Math.Clamp(IBeatmapDifficultyInfo.InverseDifficultyRange(preempt, OsuHitObject.PREEMPT_RANGE), 0, 11);
        }
    }
}
