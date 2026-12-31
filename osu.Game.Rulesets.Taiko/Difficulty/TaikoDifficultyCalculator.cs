// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Taiko.Difficulty.Preprocessing;
using osu.Game.Rulesets.Taiko.Difficulty.Preprocessing.Colour;
using osu.Game.Rulesets.Taiko.Difficulty.Preprocessing.Rhythm;
using osu.Game.Rulesets.Taiko.Difficulty.Skills;
using osu.Game.Rulesets.Taiko.Mods;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Taiko.Difficulty
{
    public class TaikoDifficultyCalculator : DifficultyCalculator
    {
        private const double difficulty_multiplier = 0.084375;
        private const double rhythm_skill_multiplier = 0.770 * difficulty_multiplier;
        private const double reading_skill_multiplier = 0.100 * difficulty_multiplier;
        private const double colour_skill_multiplier = 0.375 * difficulty_multiplier;
        private const double stamina_skill_multiplier = 0.445 * difficulty_multiplier;

        private double strainLengthBonus;
        private double patternMultiplier;

        private bool isRelax;
        private bool isConvert;

        public override int Version => 20261220;

        public TaikoDifficultyCalculator(IRulesetInfo ruleset, IWorkingBeatmap beatmap)
            : base(ruleset, beatmap)
        {
        }

        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods)
        {
            isConvert = beatmap.BeatmapInfo.Ruleset.OnlineID == 0;
            isRelax = mods.Any(h => h is TaikoModRelax);

            return new Skill[]
            {
                new Rhythm(mods),
                new Reading(mods),
                new Colour(mods),
                new Stamina(mods, false, isConvert),
                new Stamina(mods, true, isConvert)
            };
        }

        protected override Mod[] DifficultyAdjustmentMods => new Mod[]
        {
            new TaikoModDoubleTime(),
            new TaikoModHalfTime(),
            new TaikoModEasy(),
            new TaikoModHardRock(),
        };

        // Extended limits remain available in gameplay. Rate them at the normal limit, for difficulty and pp alike.
        protected override Mod CreatePlayableMod(Mod mod) =>
            mod is ModDifficultyAdjust adjust ? adjust.CreateWithinNormalLimits() : base.CreatePlayableMod(mod);

        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
        {
            var difficultyHitObjects = new List<DifficultyHitObject>();
            var centreObjects = new List<TaikoDifficultyHitObject>();
            var rimObjects = new List<TaikoDifficultyHitObject>();
            var noteObjects = new List<TaikoDifficultyHitObject>();

            double clockRate = ModUtils.CalculateRateWithMods(mods);

            // Wind Up and Wind Down change the rate over the beatmap. Time every object as it is played,
            // and give each the rate at its start. The ramp is incompatible with every other rate mod.
            var ramp = mods.OfType<ModTimeRamp>().FirstOrDefault();

            // Generate TaikoDifficultyHitObjects from the beatmap's hit objects.
            for (int i = 2; i < beatmap.HitObjects.Count; i++)
            {
                difficultyHitObjects.Add(new TaikoDifficultyHitObject(
                    beatmap.HitObjects[i],
                    beatmap.HitObjects[i - 1],
                    ramp?.ApplyToRate(beatmap.HitObjects[i].StartTime) ?? clockRate,
                    ramp == null ? null : ramp.ToPlayTime,
                    difficultyHitObjects,
                    centreObjects,
                    rimObjects,
                    noteObjects,
                    difficultyHitObjects.Count,
                    beatmap.ControlPointInfo,
                    beatmap.Difficulty.SliderMultiplier
                ));
            }

            TaikoColourDifficultyPreprocessor.ProcessAndAssign(difficultyHitObjects);
            TaikoRhythmDifficultyPreprocessor.ProcessAndAssign(noteObjects);

            return difficultyHitObjects;
        }

        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
        {
            if (beatmap.HitObjects.Count == 0)
                return new TaikoDifficultyAttributes { Mods = mods };

            var rhythm = skills.OfType<Rhythm>().Single();
            var reading = skills.OfType<Reading>().Single();
            var colour = skills.OfType<Colour>().Single();
            var stamina = skills.OfType<Stamina>().Single(s => !s.SingleColourStamina);
            var singleColourStamina = skills.OfType<Stamina>().Single(s => s.SingleColourStamina);

            double staminaDifficultyValue = stamina.DifficultyValue();

            double rhythmSkill = rhythm.DifficultyValue() * rhythm_skill_multiplier;
            double readingSkill = reading.DifficultyValue() * reading_skill_multiplier;
            double colourSkill = colour.DifficultyValue() * colour_skill_multiplier;
            double staminaSkill = staminaDifficultyValue * stamina_skill_multiplier;
            double monoStaminaSkill = singleColourStamina.DifficultyValue() * stamina_skill_multiplier;
            double monoStaminaFactor = staminaSkill > 0 ? DiffUtils.Pow(Math.Clamp(monoStaminaSkill / staminaSkill, 0, 1), 5) : 1;

            double staminaDifficultStrains = stamina.CountTopWeightedStrains(staminaDifficultyValue);

            // As we don't have pattern integration in taiko, we apply the other two skills relative to rhythm.
            patternMultiplier = DiffUtils.Pow(staminaSkill * colourSkill, 0.10);

            strainLengthBonus = 1 + 0.15 * DiffUtils.ReverseLerp(staminaDifficultStrains, 1000, 1555);

            double combinedRating = combinedDifficultyValue(rhythm, reading, colour, stamina, out double consistencyFactor);
            double starRating = rescale(combinedRating * 1.4);

            // Calculate proportional contribution of each skill to the combinedRating.
            // A prefix shorter than three objects has no transitions to rate.
            double totalSkill = rhythmSkill + readingSkill + colourSkill + staminaSkill;
            double skillRating = totalSkill > 0 ? starRating / totalSkill : 0;

            double rhythmDifficulty = rhythmSkill * skillRating;
            double readingDifficulty = readingSkill * skillRating;
            double colourDifficulty = colourSkill * skillRating;
            double staminaDifficulty = staminaSkill * skillRating;
            double mechanicalDifficulty = colourDifficulty + staminaDifficulty; // Mechanical difficulty is the sum of colour and stamina difficulties.

            TaikoDifficultyAttributes attributes = new TaikoDifficultyAttributes
            {
                StarRating = starRating,
                Mods = mods,
                MechanicalDifficulty = mechanicalDifficulty,
                RhythmDifficulty = rhythmDifficulty,
                ReadingDifficulty = readingDifficulty,
                ColourDifficulty = colourDifficulty,
                StaminaDifficulty = staminaDifficulty,
                MonoStaminaFactor = monoStaminaFactor,
                StaminaTopStrains = staminaDifficultStrains,
                ConsistencyFactor = consistencyFactor,
                MaxCombo = beatmap.GetMaxCombo(),
            };

            return attributes;
        }

        /// <summary>
        /// Combines the trailing peaks of all skills at each instant and integrates them in rank order.
        /// </summary>
        private double combinedDifficultyValue(Rhythm rhythm, Reading reading, Colour colour, Stamina stamina, out double consistencyFactor)
        {
            List<double> hitObjectStrainPeaks = combinePeaks(
                rhythm.GetObjectDifficulties(),
                reading.GetObjectDifficulties(),
                colour.GetObjectDifficulties(),
                stamina.GetObjectDifficulties()
            );

            if (hitObjectStrainPeaks.Count == 0)
            {
                consistencyFactor = 0;
                return 0;
            }

            // The average of the top 5% of strain peaks from hit objects.
            double topAverageHitObjectStrain = hitObjectStrainPeaks.OrderDescending().Take(1 + hitObjectStrainPeaks.Count / 20).Average();

            // Calculates a consistency factor as the sum of difficulty from hit objects compared to if every object were as hard as the hardest.
            // The top average strain is used instead of the very hardest to prevent exceptionally hard objects lowering the factor.
            consistencyFactor = hitObjectStrainPeaks.Sum() / (topAverageHitObjectStrain * hitObjectStrainPeaks.Count);

            // Combine simultaneous peaks before ranking. Each skill can switch between a plateau and
            // exponential decay at a different instant, so split at every boundary of all four curves.
            using var r = rhythm.GetStrainPeaks().GetEnumerator();
            using var v = reading.GetStrainPeaks().GetEnumerator();
            using var c = colour.GetStrainPeaks().GetEnumerator();
            using var s = stamina.GetStrainPeaks().GetEnumerator();

            if (!r.MoveNext() || !v.MoveNext() || !c.MoveNext() || !s.MoveNext())
                return 0;

            var curve = new DecreasingRearrangement();
            double start = r.Current.Start;

            while (true)
            {
                double end = Math.Min(Math.Min(r.Current.End, v.Current.End), Math.Min(c.Current.End, s.Current.End));

                if (end > start)
                {
                    double startValue = valueAt(start);
                    double tailFloor = Math.Max(1e-300, startValue * 1e-15);
                    addInterval(start, end, startValue, valueAt(end), tailFloor);
                }

                if ((r.Current.End <= end && !r.MoveNext()) || (v.Current.End <= end && !v.MoveNext()) ||
                    (c.Current.End <= end && !c.MoveNext()) || (s.Current.End <= end && !s.MoveNext()))
                    break;

                start = end;
            }

            return rhythm.RatePeakCurve(curve);

            double valueAt(double t) => combine(r.Current.ValueAt(t), v.Current.ValueAt(t), c.Current.ValueAt(t), s.Current.ValueAt(t));

            // A norm of different exponentials is not itself exponential. Interpolate in log space,
            // subdividing where the midpoint differs from the geometric mean or where the tail decays below the floor.
            void addInterval(double from, double to, double top, double bottom, double tailFloor)
            {
                if (top <= tailFloor)
                    return;

                if (top - bottom <= top * 1e-7)
                {
                    curve.AddConstant((top + bottom) / 2, to - from);
                    return;
                }

                double mid = (from + to) / 2;
                double middle = valueAt(mid);

                if (bottom <= tailFloor)
                {
                    if (mid > from && mid < to)
                    {
                        addInterval(from, mid, top, middle, tailFloor);
                        addInterval(mid, to, middle, bottom, tailFloor);
                    }

                    return;
                }

                double geometricMean = Math.Sqrt(top) * Math.Sqrt(bottom);

                if (mid > from && mid < to && Math.Abs(middle - geometricMean) > geometricMean * 1e-6)
                {
                    addInterval(from, mid, top, middle, tailFloor);
                    addInterval(mid, to, middle, bottom, tailFloor);
                    return;
                }

                double logRatio = Math.Log(top) - Math.Log(bottom);
                if (!(logRatio > 0) || !double.IsFinite(logRatio))
                    return;

                double kappa = (to - from) / logRatio;
                if (kappa > 0 && double.IsFinite(kappa))
                    curve.AddDecaying(top, to - from, kappa);
            }
        }

        private double combine(double rhythm, double reading, double colour, double stamina)
        {
            double rhythmPeak = rhythm * rhythm_skill_multiplier * patternMultiplier;
            double readingPeak = reading * reading_skill_multiplier;
            double colourPeak = isRelax ? 0 : colour * colour_skill_multiplier;
            double staminaPeak = stamina * stamina_skill_multiplier * strainLengthBonus;
            staminaPeak /= isConvert || isRelax ? 1.5 : 1.0;

            return DiffUtils.Norm(2, DiffUtils.Norm(1.5, colourPeak, staminaPeak), rhythmPeak, readingPeak);
        }

        private List<double> combinePeaks(IReadOnlyList<double> rhythmPeaks, IReadOnlyList<double> readingPeaks, IReadOnlyList<double> colourPeaks, IReadOnlyList<double> staminaPeaks)
        {
            var combinedPeaks = new List<double>();

            for (int i = 0; i < colourPeaks.Count; i++)
            {
                double peak = combine(rhythmPeaks[i], readingPeaks[i], colourPeaks[i], staminaPeaks[i]);

                if (peak > 0)
                    combinedPeaks.Add(peak);
            }

            return combinedPeaks;
        }

        /// <summary>
        /// Applies a final re-scaling of the star rating.
        /// </summary>
        /// <param name="sr">The raw star rating value before re-scaling.</param>
        private static double rescale(double sr)
        {
            if (sr < 0)
                return sr;

            return 10.43 * Math.Log(sr / 8 + 1);
        }
    }
}
