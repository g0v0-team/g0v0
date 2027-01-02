// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Difficulty.Skills;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Scoring;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    /// <summary>
    /// Judgements, difficulty and penalties for one score. No mutable state is shared between plays.
    /// </summary>
    internal sealed class OsuPerformanceCalculation
    {
        private static readonly ScoreProcessor score_processor = new OsuScoreProcessor();

        private readonly bool aggregateSliders;
        private readonly bool usingScoreV2;

        private readonly double accuracy;
        private readonly double relevantHits;
        private readonly double relaxHeadAccuracy;
        private readonly int scoreMaxCombo;
        private readonly int countGreat;
        private readonly int countOk;
        private readonly int countMeh;
        private readonly int countMiss;

        /// <summary>
        /// Missed slider ticks that includes missed reverse arrows. Will only be correct on non-classic scores
        /// </summary>
        private readonly int countSliderTickMiss;

        /// <summary>
        /// Amount of missed slider tails that don't break combo. Will only be correct on non-classic scores
        /// </summary>
        private readonly int countSliderEndsDropped;

        /// <summary>
        /// Estimated total amount of combo breaks
        /// </summary>
        private readonly double effectiveMissCount;

        private readonly double relaxRateMultiplier;
        private readonly double overallDifficulty;
        private readonly double approachRate;
        private readonly double drainRate;

        private readonly Mod[] mods;

        private readonly double? speedDeviation;

        private readonly bool dedicatedRelax;

        private readonly double aimEstimatedSliderBreaks;
        private readonly double speedEstimatedSliderBreaks;

        private readonly bool relax;
        private readonly int maxCombo;
        private readonly int manualSpinners;
        private readonly int manualJudgements;
        private readonly double comboBasedEstimatedMissCount;
        private readonly OsuDifficultyAttributes attributes;

        public OsuPerformanceCalculation(IScoreInfo score, Mod[] mods, OsuDifficultyAttributes attributes, bool useRelaxSkill)
        {
            this.attributes = attributes;
            this.mods = mods;
            relax = mods.Any(m => m is OsuModRelax);
            dedicatedRelax = useRelaxSkill && relax;

            // Both score versions aggregate the slider into a parent result. V2 times the
            // head as well, which is a separate question from how to estimate slider breaks.
            aggregateSliders = mods.Any(m => m is ModScoreV1 or ModScoreV2 or OsuModClassic { NoSliderHeadAccuracy.Value: true });
            usingScoreV2 = mods.Any(m => m is ModScoreV2);

            accuracy = Math.Clamp(score.Accuracy, 0, 1);
            countGreat = score.Statistics.GetValueOrDefault(HitResult.Great);
            countOk = score.Statistics.GetValueOrDefault(HitResult.Ok);
            countMeh = score.Statistics.GetValueOrDefault(HitResult.Meh);
            countMiss = score.Statistics.GetValueOrDefault(HitResult.Miss);
            countSliderEndsDropped = Math.Max(0, attributes.SliderCount - score.Statistics.GetValueOrDefault(HitResult.SliderTailHit));
            countSliderTickMiss = score.Statistics.GetValueOrDefault(HitResult.LargeTickMiss);

            // Keep gameplay statistics intact. Free greats cannot dilute accuracy, misses or
            // timing variance, extend the rated combo, or count towards Spun Out.
            int automatic = Math.Clamp(attributes.AutoSpinnerCount, 0, Math.Min(attributes.SpinnerCount, countGreat));
            manualSpinners = attributes.SpinnerCount - automatic;
            manualJudgements = totalHits - automatic;
            maxCombo = Math.Max(0, attributes.MaxCombo - automatic);

            if (automatic == 0)
                scoreMaxCombo = Math.Clamp(score.MaxCombo, 0, maxCombo);
            else if (tryGetManualMaxCombo(score, out int manualMaxCombo))
                scoreMaxCombo = Math.Clamp(manualMaxCombo, 0, maxCombo);
            else
            {
                // Without per-object results only an upper bound on a manual run is known: the score's
                // longest run cannot retain automatic spinners, and cannot exceed the manual hits made.
                int manualSuccessfulHits = Math.Max(0, manualJudgements - countMiss);
                scoreMaxCombo = Math.Clamp(Math.Min(score.MaxCombo, manualSuccessfulHits), 0, maxCombo);
            }

            accuracy = accuracyWithout(score, automatic);
            countGreat -= automatic;

            // Relax gets every head in a parked stack for free. Rate mistakes against
            // the first target and the weighted transitions, even with no replay.
            relevantHits = totalHits;
            if (relax && totalHits > 0)
            {
                if ((attributes.RelaxMovementCount ?? attributes.AimMovementCount) is double movement)
                    relevantHits = Math.Clamp(1 + movement, 1, totalHits);

                double lost = 4.0 * countOk + 5.0 * countMeh + 6.0 * countMiss;
                relaxHeadAccuracy = Math.Max(0, 1 - lost / (6 * relevantHits));
                accuracy = Math.Min(accuracy, relaxHeadAccuracy);
            }

            var difficulty = OsuPerformanceCalculator.GetModdedDifficulty(score, mods);

            double clockRate = ModUtils.CalculateEffectiveRateWithMods(mods);

            if (dedicatedRelax)
            {
                double fraction = Relax.RateBonusFraction(clockRate);

                // Keep the duration-based ceiling. Older cached attributes have no local
                // weights, so only grant the bonus guaranteed at the fastest rate.
                if (mods.OfType<ModWindDown>().FirstOrDefault() is { } windDown)
                    fraction = Math.Min(fraction, attributes.RelaxWindDownBonusFraction ?? Relax.RateBonusFraction(windDown.InitialRate.Value));

                relaxRateMultiplier = 1 + relax_clock_rate_bonus * fraction;
            }

            HitWindows hitWindows = new OsuHitWindows();
            hitWindows.SetDifficulty(difficulty.OverallDifficulty);

            double greatHitWindow = hitWindows.WindowFor(HitResult.Great) / clockRate;
            double okHitWindow = hitWindows.WindowFor(HitResult.Ok) / clockRate;
            double mehHitWindow = hitWindows.WindowFor(HitResult.Meh) / clockRate;

            approachRate = OsuPerformanceCalculator.CalculateRateAdjustedApproachRate(difficulty.ApproachRate, clockRate);
            overallDifficulty = (79.5 - greatHitWindow) / 6;
            if (dedicatedRelax)
                overallDifficulty = Math.Clamp(overallDifficulty, 0, 10);

            drainRate = difficulty.DrainRate;

            comboBasedEstimatedMissCount = calculateComboBasedEstimatedMissCount();
            effectiveMissCount = comboBasedEstimatedMissCount;

            effectiveMissCount = Math.Max(countMiss, effectiveMissCount);
            effectiveMissCount = Math.Min(totalHits, effectiveMissCount);
            effectiveMissCount = Math.Max(0, effectiveMissCount);

            if (effectiveMissCount > 0)
            {
                aimEstimatedSliderBreaks = calculateEstimatedSliderBreaks(attributes.AimTopWeightedSliderFactor);
                speedEstimatedSliderBreaks = calculateEstimatedSliderBreaks(attributes.SpeedTopWeightedSliderFactor);
            }

            speedDeviation = relax ? null : OsuPerformanceCalculator.CalculateSpeedDeviation(attributes.SpeedNoteCount, totalHits, countOk, countMeh, countMiss, greatHitWindow, okHitWindow, mehHitWindow);

            if (relax && !dedicatedRelax)
            {
                // The standard Relax skill estimates late arrivals as additional misses.
                double od = Math.Clamp(overallDifficulty / 13.33, 0, 1);
                effectiveMissCount = Math.Min(totalHits, effectiveMissCount + countOk * 0.75 * (1 - od) + countMeh * (1 - DiffUtils.Pow(od, 5)));
            }
        }

        public OsuPerformanceAttributes Calculate()
        {
            if (totalHits <= 0)
                return new OsuPerformanceAttributes();

            double multiplier = OsuPerformanceCalculator.PERFORMANCE_BASE_MULTIPLIER;

            if (!relax)
                multiplier *= OsuPerformanceCalculator.AccuracyCurveMultiplier(accuracy);

            if (mods.Any(m => m is OsuModNoFail))
                multiplier *= Math.Max(0.90, 1.0 - 0.02 * effectiveMissCount);

            if (mods.Any(m => m is OsuModSpunOut) && manualJudgements > 0)
                multiplier *= 1.0 - DiffUtils.Pow(Math.Min(1, (double)manualSpinners / manualJudgements), 0.85);

            if (dedicatedRelax)
                multiplier *= OsuModSpecificPerformanceCalculator.RELAX_MULTIPLIER;

            double aimValue = computeAimValue();
            double speedValue = computeSpeedValue();
            double accuracyValue = computeAccuracyValue();
            double readingValue = computeReadingValue();
            double flashlightValue = computeFlashlightValue();
            double cognitionValue = OsuDifficultyCalculator.SumCognitionDifficulty(readingValue, flashlightValue);

            if (dedicatedRelax)
                aimValue *= 1.715;

            double totalValue = DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, aimValue, speedValue, accuracyValue, cognitionValue) * multiplier;

            if (dedicatedRelax && (countMiss > 0 || countOk > 0 || countMeh > 0))
            {
                // Spinners too short to need spinning are free greats, so never let them absorb misses.
                double route = RelaxRoute.Fraction(attributes.RelaxMotionCurve, countMiss, countOk, countMeh);
                aimValue *= route;
                flashlightValue *= route;
                readingValue *= route;
                totalValue *= route;
            }

            // On a touch device Relax only needs the motion two fingers still need. The square root keeps ordinary
            // jump maps at roughly the share upstream leaves for Touch Device, while removing two-spot alternation.
            if (dedicatedRelax && attributes.RelaxTouchMotion is double touchMotion && mods.Any(m => m is OsuModTouchDevice))
            {
                double touch = Math.Pow(touchMotion, OsuModSpecificPerformanceCalculator.RELAX_TOUCH_MOTION_EXPONENT);
                aimValue *= touch;
                flashlightValue *= touch;
                readingValue *= touch;
                totalValue *= touch;
            }

            return new OsuPerformanceAttributes
            {
                Aim = aimValue,
                Speed = speedValue,
                Accuracy = accuracyValue,
                Flashlight = flashlightValue,
                Reading = readingValue,
                EffectiveMissCount = effectiveMissCount,
                ComboBasedEstimatedMissCount = comboBasedEstimatedMissCount,
                AimEstimatedSliderBreaks = aimEstimatedSliderBreaks,
                SpeedEstimatedSliderBreaks = speedEstimatedSliderBreaks,
                SpeedDeviation = speedDeviation,
                Total = totalValue
            };
        }

        private double computeAimValue()
        {
            if (mods.Any(h => h is OsuModAutopilot))
                return 0.0;

            double aimDifficulty = attributes.AimDifficulty;

            if (attributes.SliderCount > 0 && attributes.AimDifficultSliderCount > 0)
            {
                double estimateImproperlyFollowedDifficultSliders;

                if (aggregateSliders)
                {
                    // When the score is considered classic (regardless if it was made on old client or not) we consider all missing combo to be dropped difficult sliders
                    int maximumPossibleDroppedSliders = totalImperfectHits;
                    estimateImproperlyFollowedDifficultSliders = Math.Clamp(Math.Min(maximumPossibleDroppedSliders, maxCombo - scoreMaxCombo), 0, attributes.AimDifficultSliderCount);
                }
                else
                {
                    // We add tick misses here since they too mean that the player didn't follow the slider properly
                    // We however aren't adding misses here because missing slider heads has a harsh penalty by itself and doesn't mean that the rest of the slider wasn't followed properly
                    estimateImproperlyFollowedDifficultSliders = Math.Clamp(countSliderEndsDropped + countSliderTickMiss, 0, attributes.AimDifficultSliderCount);
                }

                double sliderNerfFactor = (1 - attributes.SliderFactor) * DiffUtils.Pow(1 - estimateImproperlyFollowedDifficultSliders / attributes.AimDifficultSliderCount, 3)
                                          + attributes.SliderFactor;
                aimDifficulty *= sliderNerfFactor;
            }

            double aimValue = OsuPerformanceCalculator.DifficultyToPerformance(aimDifficulty);

            double lengthBonusBase = dedicatedRelax ? 0.88 : 0.95;
            double hitMultiple = dedicatedRelax ? 0.4 : 0.35;
            double lengthHits = Math.Min(aimLength(), relevantHits);
            double lengthBonus = lengthBonusBase + hitMultiple * Math.Min(1.0, lengthHits / 2000.0) +
                                 (lengthHits > 2000 ? Math.Log10(lengthHits / 2000.0) * 0.5 : 0.0);
            aimValue *= lengthBonus;

            if (dedicatedRelax)
                aimValue *= relaxAimScale(OsuPerformanceCalculator.DifficultyToPerformance(attributes.AimDifficulty) * lengthBonus, lengthHits);

            if (effectiveMissCount > 0)
            {
                double relevantMissCount = Math.Min(effectiveMissCount + aimEstimatedSliderBreaks, totalImperfectHits + countSliderTickMiss);

                aimValue *= calculateMissPenalty(relevantMissCount, attributes.AimDifficultStrainCount);
            }

            // TC bonuses are excluded when blinds is present as the increased visual difficulty is unimportant when notes cannot be seen.
            // When FlashlightDifficulty is populated for Blinds, memory difficulty is already accounted for there without double-counting aim.
            if (mods.Any(m => m is OsuModBlinds) && attributes.FlashlightDifficulty == null)
            {
                // Only aimed objects add memory load. Diminishing returns keep long maps
                // from getting an unbounded multiplier on top of the usual length bonus.
                double memory = lengthHits / (1 + lengthHits / 1000.0);
                aimValue *= 1.3 + memory * 0.0016 / (1 + 2 * effectiveMissCount) * DiffUtils.Pow(accuracy, 16) * (1 - 0.003 * drainRate * drainRate);
            }
            else if (mods.Any(m => m is OsuModTraceable) && !mods.Any(m => m is OsuModBlinds))
            {
                aimValue *= 1.0 + calculateTraceableBonus(attributes.SliderFactor);
            }

            // Slider tracking is already evaluated above. Apply the steep precision
            // scaling only to head judgements, keeping the usual small accuracy bonus.
            if (dedicatedRelax)
                aimValue *= (0.3 + accuracy / 2) * DiffUtils.Pow(relaxHeadAccuracy, 22);
            else
                aimValue *= accuracy;

            // It is important to consider accuracy difficulty when scaling with accuracy.
            aimValue *= 0.98 + Math.Pow(Math.Max(0.0, overallDifficulty), 2) / 2500.0;

            if (dedicatedRelax)
                aimValue *= relaxRateMultiplier;

            return aimValue;
        }

        private double computeSpeedValue()
        {
            if (speedDeviation == null || attributes.SpeedDifficulty <= 0)
                return 0.0;

            double speedValue = HarmonicSkill.DifficultyToPerformance(attributes.SpeedDifficulty);

            if (effectiveMissCount > 0)
            {
                double relevantMissCount = Math.Min(effectiveMissCount + speedEstimatedSliderBreaks, totalImperfectHits + countSliderTickMiss);

                speedValue *= calculateMissPenalty(relevantMissCount, attributes.SpeedDifficultStrainCount);
            }

            if (mods.Any(m => m is OsuModBlinds) && attributes.FlashlightDifficulty == null)
            {
                // Increasing the speed value by object count for Blinds isn't ideal, so the minimum buff is given.
                speedValue *= 1.12;
            }

            double speedHighDeviationMultiplier = calculateSpeedHighDeviationNerf();
            speedValue *= speedHighDeviationMultiplier;

            // An effective hit window is created based on the speed SR. The higher the speed difficulty, the shorter the hit window.
            // For example, a speed SR of 4.0 leads to an effective hit window of 20ms, which is OD 10.
            double effectiveHitWindow = 20 * DiffUtils.Pow(4 / attributes.SpeedDifficulty, 0.35);

            // Find the proportion of 300s on speed notes assuming the hit window was the effective hit window.
            double effectiveAccuracy = DiffUtils.Erf(effectiveHitWindow / (double)speedDeviation);

            // Scale speed value by normalized accuracy.
            speedValue *= DiffUtils.Pow(effectiveAccuracy, 2);

            return speedValue;
        }

        private const double relax_clock_rate_bonus = 0.2;

        // Calibrated on SS. Use the unpenalised aim as the reference so a miss or slider
        // break cannot increase the multiplier. The entire bonus follows aim penalties.
        private double relaxAimScale(double baseAim, double moving)
        {
            int targets = attributes.HitCircleCount + attributes.SliderCount;
            if (targets == 0 || baseAim <= 0)
                return 1;

            double movement = DiffUtils.Smootherstep(attributes.AimDifficulty, 0, 0.5)
                              * DiffUtils.Smootherstep(attributes.AimDifficultStrainCount / targets, 0, 0.05);
            double length = DiffUtils.Pow(moving / 1000.0, moving < 1000 ? 0.3 : 0.1);
            double reference = baseAim * relaxRateMultiplier;
            double ratio = 205 * Math.Exp(0.415 * (overallDifficulty - 10)) * length / reference;
            double bonus = 0.87 * DiffUtils.Pow(ratio, 1.05);

            // Relax taps by itself, so a great is lost only by arriving late, and arriving late takes a move
            // near the limit of the player's speed. The timing bonus is therefore bounded by a multiple of the
            // aim it follows, smoothly, instead of the former cap of 24 times aim that let easy maps at a high
            // overall difficulty earn nearly the full bonus.
            return 1 + movement * bonus / (1 + bonus / relax_timing_aim_limit);
        }

        /// <summary>
        /// The most the Relax timing bonus can add, as a multiple of the aim value it scales.
        /// </summary>
        private const double relax_timing_aim_limit = 2;

        private double computeAccuracyValue()
        {
            if (relax)
                return 0;

            // Only timed judgements contribute. Score version overrides the Classic slider head setting.
            bool timedSliderHeads = usingScoreV2
                                    || !mods.Any(m => m is ModScoreV1 or OsuModClassic { NoSliderHeadAccuracy.Value: true });
            int timedObjects = attributes.HitCircleCount + (timedSliderHeads ? attributes.SliderCount : 0);
            if (timedObjects == 0)
                return 0;

            // Assume all untimed objects were greats before estimating the accuracy of timed hits.
            int timedGreats = countGreat - Math.Max(totalHits - timedObjects, 0);
            double timedAccuracy = Math.Clamp((timedGreats * 6.0 + countOk * 2.0 + countMeh) / (timedObjects * 6.0), 0, 1);

            // Clock rate can raise effective OD beyond the normal difficulty range even on a
            // bounded map. Keep the slope at OD10 and limit the extra exponent to half an OD.
            const double extra_od = 0.5;
            double accuracyDifficulty = overallDifficulty <= 10
                ? overallDifficulty
                : 10 + extra_od * (1 - Math.Exp(-(overallDifficulty - 10) / extra_od));

            double accuracyValue = DiffUtils.Pow(1.52163, accuracyDifficulty) * DiffUtils.Pow(timedAccuracy, 24) * 2.83;

            accuracyValue *= DiffUtils.Pow(timedObjects / 1000.0, timedObjects < 1000 ? 0.3 : 0.1);

            // A handful of hits gives little evidence of sustained precision. The extra penalty
            // and its first two derivatives vanish where the original length curve takes over.
            const int full_accuracy_sample = 100;
            if (timedObjects < full_accuracy_sample)
            {
                double deficit = 1 - (double)timedObjects / full_accuracy_sample;
                accuracyValue *= 1 - deficit * deficit * deficit;
            }

            // Increasing the accuracy value by object count for Blinds isn't ideal, so the minimum buff is given.
            if (mods.Any(m => m is OsuModBlinds) && attributes.FlashlightDifficulty == null)
                accuracyValue *= 1.14;
            else if (mods.Any(m => m is OsuModTraceable) && !mods.Any(m => m is OsuModBlinds))
            {
                // Decrease bonus for AR > 10
                accuracyValue *= 1 + 0.08 * DiffUtils.ReverseLerp(approachRate, 11.5, 10);
            }

            return accuracyValue;
        }

        private double computeFlashlightValue()
        {
            if (attributes.FlashlightDifficulty is not double difficulty)
                return 0.0;

            var flashlight = mods.OfType<OsuModFlashlight>().FirstOrDefault();
            if (flashlight == null && !mods.Any(m => m is OsuModBlinds))
                return 0.0;

            double flashlightValue = Flashlight.DifficultyToPerformance(difficulty);

            // Keep the default reward for smaller apertures and taper to 10% at double size.
            if (flashlight != null)
            {
                flashlightValue *= Math.Pow(10, 1 - Math.Clamp(flashlight.SizeMultiplier.Value, 1.0, 2.0));

                // Match the V2 score bonus for a fixed aperture that never shrinks with combo.
                if (!flashlight.ComboBasedSize.Value)
                    flashlightValue *= 0.2;
            }

            // Penalize misses by assessing # of misses relative to the total # of objects. Default a 3% reduction for any # of misses.
            if (effectiveMissCount > 0)
                flashlightValue *= 0.97 * DiffUtils.Pow(1 - DiffUtils.Pow(Math.Min(1, effectiveMissCount / relevantHits), 0.775), DiffUtils.Pow(effectiveMissCount, .875));

            flashlightValue *= getComboScalingFactor();

            // Scale the flashlight value with accuracy strongly enough to discourage 50-spam mashing.
            flashlightValue *= DiffUtils.Pow(accuracy, 2);

            return flashlightValue;
        }

        private double computeReadingValue()
        {
            double readingValue = HarmonicSkill.DifficultyToPerformance(attributes.ReadingDifficulty);

            if (effectiveMissCount > 0)
                readingValue *= calculateMissPenalty(effectiveMissCount + aimEstimatedSliderBreaks, attributes.ReadingDifficultNoteCount);

            // Scale the reading value with accuracy _harshly_.
            readingValue *= DiffUtils.Pow(accuracy, 3);

            return readingValue;
        }

        private double calculateComboBasedEstimatedMissCount()
        {
            if (attributes.SliderCount <= 0)
                return countMiss;

            double missCount = countMiss;

            if (aggregateSliders)
            {
                // If sliders in the map are hard - it's likely for player to drop sliderends
                // If map has easy sliders - it's more likely for player to sliderbreak
                double likelyMissedSliderendPortion = 0.04 + 0.06 * DiffUtils.Pow(Math.Min(attributes.AimTopWeightedSliderFactor, 1), 2);

                // Consider that full combo is maximum combo minus dropped slider tails since they don't contribute to combo but also don't break it
                // In classic scores we can't know the amount of dropped sliders so we estimate it
                double fullComboThreshold = maxCombo - Math.Min(4 + likelyMissedSliderendPortion * attributes.SliderCount, attributes.SliderCount);

                if (scoreMaxCombo < fullComboThreshold)
                    missCount = fullComboThreshold / Math.Max(1.0, scoreMaxCombo);

                // In classic scores there can't be more misses than a sum of all non-perfect judgements
                missCount = Math.Min(missCount, totalImperfectHits);

                // Every slider has *at least* 2 combo attributed in classic mechanics.
                // If they broke on a slider with a tick, then this still works since they would have lost at least 2 combo (the tick and the end)
                // Using this as a max means a score that loses 1 combo on a map can't possibly have been a slider break.
                // It must have been a slider end.
                int maxPossibleSliderBreaks = Math.Min(attributes.SliderCount, (maxCombo - scoreMaxCombo) / 2);

                double sliderBreaks = missCount - countMiss;

                if (sliderBreaks > maxPossibleSliderBreaks)
                    missCount = countMiss + maxPossibleSliderBreaks;
            }
            else
            {
                // A tail does not break combo. Subtracting dropped tails from the
                // numerator made an extra dropped tail reduce the penalty for a missed tick.
                double fullComboThreshold = maxCombo;

                if (scoreMaxCombo < fullComboThreshold)
                    missCount = fullComboThreshold / Math.Max(1.0, scoreMaxCombo);

                // Combine regular misses with tick misses since tick misses break combo as well
                missCount = Math.Min(missCount, countSliderTickMiss + countMiss);
            }

            return missCount;
        }

        private double calculateEstimatedSliderBreaks(double topWeightedSliderFactor)
            => aggregateSliders
                ? OsuPerformanceCalculator.EstimateExtraSliderBreaks(totalImperfectHits, effectiveMissCount, topWeightedSliderFactor, scoreMaxCombo, maxCombo)
                : 0;

        // Calculates multiplier for speed to account for improper tapping based on the deviation and speed difficulty
        // https://www.desmos.com/calculator/dmogdhzofn
        private double calculateSpeedHighDeviationNerf()
        {
            if (speedDeviation == null)
                return 0;

            double speedValue = HarmonicSkill.DifficultyToPerformance(attributes.SpeedDifficulty);

            // Decides a point where the PP value achieved compared to the speed deviation is assumed to be tapped improperly. Any PP above this point is considered "excess" speed difficulty.
            // This is used to cause PP above the cutoff to scale logarithmically towards the original speed value thus nerfing the value.
            double excessSpeedDifficultyCutoff = 100 + 220 * DiffUtils.Pow(22 / speedDeviation.Value, 6.5);

            if (speedValue <= excessSpeedDifficultyCutoff)
                return 1.0;

            const double scale = 50;
            double adjustedSpeedValue = scale * (Math.Log((speedValue - excessSpeedDifficultyCutoff) / scale + 1) + excessSpeedDifficultyCutoff / scale);

            // 220 UR and less are considered tapped correctly to ensure that normal scores will be punished as little as possible
            double lerp = 1 - DiffUtils.ReverseLerp(speedDeviation.Value, 22.0, 27.0);
            adjustedSpeedValue = double.Lerp(adjustedSpeedValue, speedValue, lerp);

            return adjustedSpeedValue / speedValue;
        }

        /// <summary>
        /// Calculates a visibility bonus that is applicable to Traceable.
        /// </summary>
        private double calculateTraceableBonus(double sliderFactor = 1)
        {
            // We want to reward slider aim less, more so at lower AR
            double highApproachRateSliderVisibilityFactor = 0.5 + (DiffUtils.Pow(sliderFactor, 6) / 2);
            double lowApproachRateSliderVisibilityFactor = DiffUtils.Pow(sliderFactor, 6);

            // Start from normal curve, rewarding lower AR up to AR7
            double traceableBonus = 0.0275;
            traceableBonus += 0.025 * (12.0 - Math.Max(approachRate, 7)) * highApproachRateSliderVisibilityFactor;

            // For AR up to 0 - reduce reward for very low ARs when object is visible
            if (approachRate < 7)
                traceableBonus += 0.025 * (7.0 - Math.Max(approachRate, 0)) * lowApproachRateSliderVisibilityFactor;

            // Starting from AR0 - cap values so they won't grow to infinity
            if (approachRate < 0)
                traceableBonus += 0.025 * (1 - DiffUtils.Pow(1.5, approachRate)) * lowApproachRateSliderVisibilityFactor;

            return traceableBonus;
        }

        // Miss penalty assumes that a player will miss on the hardest parts of a map,
        // so we use the amount of relatively difficult sections to adjust miss penalty
        // to make it more punishing on maps with lower amount of hard sections.
        private double calculateMissPenalty(double missCount, double difficultStrainCount)
        {
            if (missCount <= 0)
                return 1;

            if (!dedicatedRelax)
            {
                double weight = 4 * Math.Log(Math.Max(1, difficultStrainCount));
                return 0.93 * weight / (weight + missCount);
            }

            // Relax has no tapping failure, so scale the miss budget logarithmically with
            // difficult sections and steepen decay super-linearly so multi-miss plays
            // cannot retain high PP while keeping 1-2 miss chokes gentle.
            double scale = 2.8 * Math.Log(Math.Max(Math.E, difficultStrainCount));
            double ratio = missCount / scale;
            return Math.Exp(-ratio * Math.Sqrt(ratio));
        }

        private double getComboScalingFactor() =>
            maxCombo <= 0 ? 1.0 : Math.Min(DiffUtils.Pow(scoreMaxCombo, 0.8) / DiffUtils.Pow(maxCombo, 0.8), 1.0);

        private int totalHits => countGreat + countOk + countMeh + countMiss;
        private int totalImperfectHits => countOk + countMeh + countMiss;

        /// <summary>
        /// The accuracy of the score without the given number of greats.
        /// </summary>
        private double accuracyWithout(IScoreInfo score, int greats)
        {
            if (greats == 0)
                return accuracy;

            // The base score of the best judgements that count towards accuracy, as the score processor adds it up.
            // ScoreV1 and ScoreV2 count only basic judgements (see ScoreProcessor.ResultAffectsAccuracy).
            bool basicOnly = usingScoreV2 || mods.Any(m => m is ModScoreV1);
            double maximum = score.MaximumStatistics.Where(s => basicOnly ? s.Key.IsBasic() : s.Key.AffectsAccuracy())
                                  .Sum(s => (double)s.Value * score_processor.GetBaseScoreForResult(s.Key));

            // Without maximum statistics, take the accuracy to be over judgement counts.
            if (maximum <= 0)
                maximum = score_processor.GetBaseScoreForResult(HitResult.Great) * (double)totalHits;

            double removed = score_processor.GetBaseScoreForResult(HitResult.Great) * (double)greats;

            if (maximum <= removed)
                return 0;

            return Math.Clamp((accuracy * maximum - removed) / (maximum - removed), 0, 1);
        }

        private static bool tryGetManualMaxCombo(IScoreInfo score, out int manualMaxCombo)
        {
            manualMaxCombo = 0;

            if (score is not IScoreWithReplayData { HitEvents: { Count: > 0 } hitEvents })
                return false;

            int combo = 0;

            foreach (var hitEvent in hitEvents)
            {
                if (isAutomaticSpinner(hitEvent.HitObject))
                    continue;

                if (hitEvent.Result.IncreasesCombo())
                {
                    combo++;
                    manualMaxCombo = Math.Max(manualMaxCombo, combo);
                }
                else if (hitEvent.Result.BreaksCombo())
                    combo = 0;
            }

            return true;
        }

        private static bool isAutomaticSpinner(HitObject? hitObject)
        {
            while (hitObject != null)
            {
                if (hitObject is Spinner { IsAutoCompleted: true })
                    return true;

                hitObject = hitObject.Parent;
            }

            return false;
        }

        private double aimLength()
        {
            // Allow partial movements on ordinary maps, without treating stacked taps as jumps.
            double? movement = attributes.RelaxMovementCount ?? attributes.AimMovementCount;
            int targets = Math.Min(totalHits, attributes.HitCircleCount + attributes.SliderCount);
            return movement is double count ? Math.Clamp(1.25 * count, 0, targets) : targets;
        }
    }
}
