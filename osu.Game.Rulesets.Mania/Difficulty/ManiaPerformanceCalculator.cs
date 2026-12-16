// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty;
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
