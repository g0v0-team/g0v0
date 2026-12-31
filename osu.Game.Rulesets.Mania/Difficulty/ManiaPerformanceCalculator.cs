// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mania.Scoring;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Mania.Difficulty
{
    public class ManiaPerformanceCalculator : PerformanceCalculator
    {
        private int countPerfect;
        private int countGreat;
        private int countGood;
        private int countOk;
        private int countMeh;
        private int countMiss;
        private double scoreAccuracy;

        public ManiaPerformanceCalculator()
            : base(new ManiaRuleset())
        {
        }

        protected override PerformanceAttributes CreatePerformanceAttributes(IScoreInfo score, Mod[] mods, DifficultyAttributes attributes)
        {
            var maniaAttributes = (ManiaDifficultyAttributes)attributes;

            countPerfect = score.Statistics.GetValueOrDefault(HitResult.Perfect);
            countGreat = score.Statistics.GetValueOrDefault(HitResult.Great);
            countGood = score.Statistics.GetValueOrDefault(HitResult.Good);
            countOk = score.Statistics.GetValueOrDefault(HitResult.Ok);
            countMeh = score.Statistics.GetValueOrDefault(HitResult.Meh);
            countMiss = Math.Max(0, score.Statistics.GetValueOrDefault(HitResult.Miss));
            scoreAccuracy = Math.Clamp(calculateCustomAccuracy(), 0, 1);
            scoreAccuracy = applyMashing(scoreAccuracy, maniaAttributes);

            double multiplier = 1.0;

            if (mods.Any(m => m is ModNoFail))
                multiplier *= 0.75;
            if (mods.Any(m => m is ModEasy))
                multiplier *= 0.90;

            double difficultyValue = computeDifficultyValue(maniaAttributes);
            double varietyMultiplier = computeVarietyMultiplier(maniaAttributes.Variety);
            double accMultiplier = computeAccMultiplier(scoreAccuracy, maniaAttributes.AccScalar);
            double lengthMultiplier = computeLengthMultiplier(maniaAttributes.TotalNotes, maniaAttributes.StarRating);
            double totalValue = difficultyValue * multiplier * varietyMultiplier * accMultiplier * lengthMultiplier;

            return new ManiaPerformanceAttributes
            {
                Difficulty = difficultyValue,
                VarietyMultiplier = varietyMultiplier,
                AccMultiplier = accMultiplier,
                LengthMultiplier = lengthMultiplier,
                Total = totalValue
            };
        }

        private double computeDifficultyValue(ManiaDifficultyAttributes attributes)
        {
            return 9.8 * Math.Pow(Math.Max(attributes.StarRating - 0.15, 0.05), 2.2) // Star rating to pp curve
                       * performanceProportion(scoreAccuracy);
        }

        /// <summary>
        /// The share of the difficulty value awarded for an accuracy, from none at 80% to all of it at 100%.
        /// </summary>
        private static double performanceProportion(double accuracy)
        {
            if (accuracy <= 0.8)
                return 0;

            return 4.5 * (accuracy - 0.8) / Math.Pow(100 * (1 - accuracy) + Math.Pow(0.9, 20), 0.05);
        }

        /// <summary>
        /// The overall difficulty below which the cut for gaps in one column shorter than the great window starts to apply in full.
        /// From there to <see cref="ManiaDifficultyCalculator.MASH_REFERENCE_OVERALL_DIFFICULTY"/> it eases in.
        /// </summary>
        private const double full_floor_overall_difficulty = 5;

        /// <summary>
        /// Takes out of accuracy what wide hit windows give for free, below overall difficulty 8. The star rating shown stays as it is.
        /// </summary>
        private double applyMashing(double accuracy, ManiaDifficultyAttributes attributes)
        {
            if (attributes.ReferenceWindowRatio >= 1 || totalHits <= 0)
                return accuracy;

            accuracy = applyMashCurve(accuracy, attributes.MashCurve);
            accuracy = applyFloorCut(accuracy, attributes);
            return accuracy;
        }

        /// <summary>
        /// Every judgement below perfect is taken to fall on the most mashable judgements, greats first, then goods, oks and mehs,
        /// and loses its value times the mashing advantage of those notes. The loss eases off towards 80%, which it never crosses.
        /// </summary>
        private double applyMashCurve(double accuracy, double[] curve)
        {
            if (curve == null || curve.Length < 2 || accuracy <= 0.8)
                return accuracy;

            double n = totalHits;
            int last = curve.Length - 1;

            double cumulative(double count)
            {
                double f = Math.Clamp(count / n, 0, 1) * last;
                int lo = (int)Math.Floor(f);
                if (lo >= last) return curve[last];

                return curve[lo] + (curve[lo + 1] - curve[lo]) * (f - lo);
            }

            double loss = 0, start = 0;

            foreach (var (count, value) in new[] { (countGreat, 300.0), (countGood, 200.0), (countOk, 100.0), (countMeh, 50.0) })
            {
                loss += value * (cumulative(start + count) - cumulative(start)) * n;
                start += count;
            }

            double drop = loss / (n * 305);
            double head = accuracy - 0.8;
            return 0.8 + head * Math.Exp(-drop / head);
        }

        /// <summary>
        /// Cuts accuracy until the pp at the shown star rating equals the pp at the star rating with gaps in one column floored at the great window.
        /// </summary>
        private static double applyFloorCut(double accuracy, ManiaDifficultyAttributes attributes)
        {
            if (accuracy <= 0.8 || attributes.FlooredStarRating >= attributes.StarRating)
                return accuracy;

            double referenceOd = ManiaDifficultyCalculator.MASH_REFERENCE_OVERALL_DIFFICULTY;
            double fullRatio = windowRatio(referenceOd, full_floor_overall_difficulty);
            double weight = Math.Clamp((1 - attributes.ReferenceWindowRatio) / (1 - fullRatio), 0, 1);
            weight = weight * weight * (3 - 2 * weight);

            if (weight <= 0)
                return accuracy;

            double ratio = Math.Pow(Math.Max(attributes.FlooredStarRating - 0.15, 0.05) / Math.Max(attributes.StarRating - 0.15, 0.05), 2.2);
            double target = (1 - weight * (1 - ratio)) * accuracyPart(accuracy, attributes.AccScalar);

            double lo = 0.8, hi = 1.0;

            for (int i = 0; i < 60; i++)
            {
                double mid = (lo + hi) / 2;

                if (accuracyPart(mid, attributes.AccScalar) > target)
                    hi = mid;
                else
                    lo = mid;
            }

            return Math.Min(accuracy, lo);
        }

        private static double windowRatio(double referenceOd, double od)
        {
            var atReference = new ManiaHitWindows();
            atReference.SetDifficulty(referenceOd);
            var atOd = new ManiaHitWindows();
            atOd.SetDifficulty(od);
            return Math.Min(1, atReference.WindowFor(HitResult.Great) / atOd.WindowFor(HitResult.Great));
        }

        /// <summary>
        /// The part of pp that depends on accuracy. It rises with accuracy.
        /// </summary>
        private static double accuracyPart(double accuracy, double accScalar) => performanceProportion(accuracy) * computeAccMultiplier(accuracy, accScalar);

        private static double computeVarietyMultiplier(double variety)
        {
            const double floor = 0.945;
            const double cap = 1.055;
            const double midpoint = 3.25;
            const double steepness = 3;

            return floor + (cap - floor) / (1 + Math.Exp(-steepness * (variety - midpoint)));
        }

        private static double computeAccMultiplier(double accuracy, double accScalar)
        {
            double scaler = 0.87 + 0.26 / (1.0 + Math.Exp(-20 * (accScalar - 1)));
            double weight = Math.Pow(accuracy, 20);
            return scaler * (2 * weight - 1) + 2 - 2 * weight;
        }

        private static double computeLengthMultiplier(double totalNotes, double starRating)
        {
            if (totalNotes <= 0)
                return 0;

            return 1.1 / (1.0 + Math.Sqrt(starRating / (2 * totalNotes)));
        }

        private double totalHits => countPerfect + countOk + countGreat + countGood + countMeh + countMiss;

        /// <summary>
        /// Accuracy used to weight judgements independently from the score's actual accuracy.
        /// </summary>
        private double calculateCustomAccuracy()
        {
            if (totalHits == 0)
                return 0;

            return (countPerfect * 305 + countGreat * 300 + countGood * 200 + countOk * 100 + countMeh * 50) / (totalHits * 305);
        }
    }
}
