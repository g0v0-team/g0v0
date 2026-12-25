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
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Difficulty.Skills;
using osu.Game.Rulesets.Osu.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    public class OsuDifficultyCalculator : DifficultyCalculator
    {
        public override int Version => 20261220;

        public OsuDifficultyCalculator(IRulesetInfo ruleset, IWorkingBeatmap beatmap)
            : base(ruleset, beatmap)
        {
        }

        protected override Mod CreatePlayableMod(Mod mod) =>
            mod is OsuModDifficultyAdjust adjust ? CreateDifficultyAdjust(adjust) : base.CreatePlayableMod(mod);

        // Extended limits remain available in gameplay. Use the same bounded copy for difficulty and pp.
        internal static OsuModDifficultyAdjust CreateDifficultyAdjust(OsuModDifficultyAdjust source)
        {
            var adjust = (OsuModDifficultyAdjust)source.DeepClone();

            if (adjust.CircleSize.Value is float cs)
                adjust.CircleSize.Value = Math.Clamp(cs, 0, 10);
            if (adjust.OverallDifficulty.Value is float od)
                adjust.OverallDifficulty.Value = Math.Clamp(od, 0, 10);
            if (adjust.ApproachRate.Value is float ar)
                adjust.ApproachRate.Value = Math.Clamp(ar, 0, 11);

            return adjust;
        }

        private List<DifficultyHitObject>? relaxObjects;

        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
        {
            var attributes = createAttributes(beatmap, mods, skills);

            // CalculateTimed shares the source across prefixes. Solve a prefix only if
            // its route is actually requested, without reading any later objects.
            if (relaxObjects is { Count: > 0 } source && skills.OfType<Relax>().Any())
            {
                int length = beatmap.HitObjects.Count(requiresInput) - 1;
                if (length <= 0)
                    return attributes;

                attributes.PendingRelaxMotion = new Lazy<double[]>(() => RelaxRoute.Calculate(source.Take(length).Cast<OsuDifficultyHitObject>().ToArray()));

                if (mods.Any(m => m is OsuModTouchDevice))
                    attributes.RelaxTouchMotion = RelaxRoute.TouchMotion(source.Take(length).Cast<OsuDifficultyHitObject>().ToArray());
            }

            // Thinned difficulties rate scores with misses (see OsuThinning). Relax rates misses by its own route.
            if (!mods.Any(m => m is OsuModRelax))
            {
                // CalculateTimed passes a list that keeps growing; read only the objects of this prefix.
                var objects = beatmap.HitObjects;
                int length = objects.Count;
                int[] keep = OsuThinning.KeptCounts(attributes.HitCircleCount + attributes.SliderCount);

                if (keep.Length > 0)
                {
                    attributes.PendingThinnedCounts = keep;
                    attributes.PendingThinnedDifficulty = keep.Select(k => new Lazy<OsuDifficultyAttributes>(() => calculateThinned(beatmap, objects.Take(length), mods, k))).ToArray();
                }
            }

            return attributes;
        }

        /// <summary>
        /// The difficulty of <paramref name="beatmap"/> with only <paramref name="keep"/> of its circles and sliders, spread evenly.
        /// </summary>
        private OsuDifficultyAttributes calculateThinned(IBeatmap beatmap, IEnumerable<HitObject> objects, Mod[] mods, int keep)
        {
            var thinned = new ProgressiveCalculationBeatmap(beatmap);
            thinned.HitObjects.AddRange(OsuThinning.Thin(objects, keep));

            var skills = CreateSkills(thinned, mods);

            foreach (var hitObject in SortObjects(createDifficultyHitObjects(thinned, mods)))
            {
                foreach (var skill in skills)
                    skill.Process(hitObject);
            }

            return createAttributes(thinned, mods, skills, false);
        }

        private OsuDifficultyAttributes createAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills, bool includeLegacyScore = true)
        {
            var aim = skills.OfType<IAimSkill>().Single(a => a.IncludeSliders);
            var aimWithoutSliders = skills.OfType<IAimSkill>().Single(a => !a.IncludeSliders);
            var speed = skills.OfType<Speed>().Single();
            var flashlight = skills.OfType<Flashlight>().SingleOrDefault();
            var reading = skills.OfType<Reading>().Single();

            if (beatmap.HitObjects.Count == 0)
            {
                return new OsuDifficultyAttributes
                {
                    Mods = mods,
                    FlashlightDifficulty = flashlight != null ? 0 : null,
                };
            }

            double aimDifficultyValue = aim.DifficultyValue();
            double aimNoSlidersDifficultyValue = aimWithoutSliders.DifficultyValue();
            double speedDifficultyValue = speed.DifficultyValue();
            double readingDifficultyValue = reading.DifficultyValue();

            double aimDifficultStrainCount = aim.CountTopWeightedStrains(aimDifficultyValue);
            double speedDifficultStrainCount = speed.CountTopWeightedObjectDifficulties(speedDifficultyValue);
            double readingDifficultNoteCount = reading.CountTopWeightedObjectDifficulties(readingDifficultyValue);

            double speedNotes = speed.RelevantObjectCount();

            double aimNoSlidersTopWeightedSliderCount = aimWithoutSliders.CountTopWeightedSliders(aimNoSlidersDifficultyValue);
            double aimNoSlidersDifficultStrainCount = aimWithoutSliders.CountTopWeightedStrains(aimNoSlidersDifficultyValue);

            double aimTopWeightedSliderFactor = aimNoSlidersTopWeightedSliderCount / Math.Max(1, aimNoSlidersDifficultStrainCount - aimNoSlidersTopWeightedSliderCount);

            double speedTopWeightedSliderCount = speed.CountTopWeightedSliders(speedDifficultyValue);
            double speedTopWeightedSliderFactor = speedTopWeightedSliderCount / Math.Max(1, speedDifficultStrainCount - speedTopWeightedSliderCount);

            double difficultSliders = aim.GetDifficultSliders();

            int hitCircleCount = beatmap.HitObjects.Count(h => h is HitCircle);
            int sliderCount = beatmap.HitObjects.Count(h => h is Slider);
            int spinnerCount = beatmap.HitObjects.Count(h => h is Spinner);

            int totalHits = beatmap.HitObjects.Count;

            double aimRating = calculateAimDifficultyRating(aimDifficultyValue);
            double aimNoSlidersRating = calculateAimDifficultyRating(aimNoSlidersDifficultyValue);

            double sliderFactor = aimDifficultyValue > 0
                ? aimNoSlidersRating / aimRating
                : 1;

            // Dropping a slider must never increase aim pp, in any mode.
            sliderFactor = Math.Min(1, sliderFactor);

            double speedRating = calculateDifficultyRating(speedDifficultyValue);
            double readingRating = calculateDifficultyRating(readingDifficultyValue);

            double? flashlightRating = null;

            if (flashlight is not null)
                flashlightRating = calculateDifficultyRating(flashlight.DifficultyValue(aim.MovementCount));

            // Thinned difficulties rate scores with no legacy total score, so they skip the legacy score simulation.
            double sliderNestedScorePerObject = includeLegacyScore ? LegacyScoreUtils.CalculateNestedScorePerObject(beatmap, totalHits) : 0;
            double legacyScoreBaseMultiplier = includeLegacyScore ? LegacyScoreUtils.CalculateDifficultyPeppyStars(WorkingBeatmap.Beatmap) : 0;
            double maximumLegacyComboScore = includeLegacyScore ? new OsuLegacyScoreSimulator().Simulate(WorkingBeatmap, beatmap).ComboScore : 0;

            double baseAimPerformance = OsuPerformanceCalculator.DifficultyToPerformance(aimRating);
            double baseSpeedPerformance = HarmonicSkill.DifficultyToPerformance(speedRating);
            double baseReadingPerformance = HarmonicSkill.DifficultyToPerformance(readingRating);

            double baseFlashlightPerformance = flashlightRating != null
                ? Flashlight.DifficultyToPerformance(flashlightRating.Value)
                : 0.0;

            double baseCognitionPerformance = SumCognitionDifficulty(baseReadingPerformance, baseFlashlightPerformance);

            double basePerformance = DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, baseAimPerformance, baseSpeedPerformance, baseCognitionPerformance);

            double starRating = calculateStarRating(basePerformance);

            OsuDifficultyAttributes attributes = new OsuDifficultyAttributes
            {
                StarRating = starRating,
                Mods = mods,
                AimDifficulty = aimRating,
                AimDifficultSliderCount = difficultSliders,
                SpeedDifficulty = speedRating,
                SpeedNoteCount = speedNotes,
                FlashlightDifficulty = flashlightRating,
                ReadingDifficulty = readingRating,
                SliderFactor = sliderFactor,
                AimDifficultStrainCount = aimDifficultStrainCount,
                SpeedDifficultStrainCount = speedDifficultStrainCount,
                ReadingDifficultNoteCount = readingDifficultNoteCount,
                AimTopWeightedSliderFactor = aimTopWeightedSliderFactor,
                SpeedTopWeightedSliderFactor = speedTopWeightedSliderFactor,
                MaxCombo = beatmap.GetMaxCombo(),
                HitCircleCount = hitCircleCount,
                SliderCount = sliderCount,
                SpinnerCount = spinnerCount,
                AutoSpinnerCount = totalHits - beatmap.HitObjects.Count(requiresInput),
                AimMovementCount = aim is Aim ? aim.MovementCount : null,
                NestedScorePerObject = sliderNestedScorePerObject,
                LegacyScoreBaseMultiplier = legacyScoreBaseMultiplier,
                MaximumLegacyComboScore = maximumLegacyComboScore,
                RelaxMovementCount = aim is Relax ? aim.MovementCount : null,
            };

            return attributes;
        }

        public static double SumCognitionDifficulty(double reading, double flashlight)
        {
            if (reading <= 0)
                return flashlight;

            if (flashlight <= 0)
                return reading;

            // Nerf flashlight value in cognition sum when reading is greater than flashlight
            return DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, reading, flashlight * Math.Clamp(flashlight / reading, 0.25, 1.0));
        }

        private double calculateAimDifficultyRating(double difficultyValue) => DiffUtils.Pow(difficultyValue, 0.63) * 0.02275;

        private double calculateDifficultyRating(double difficultyValue) => Math.Sqrt(difficultyValue) * 0.0675;

        private double calculateStarRating(double basePerformance)
        {
            return Math.Cbrt(basePerformance * OsuPerformanceCalculator.PERFORMANCE_BASE_MULTIPLIER);
        }

        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
        {
            var objects = createDifficultyHitObjects(beatmap, mods);
            relaxObjects = mods.Any(m => m is OsuModRelax) ? objects : null;
            return objects;
        }

        private static bool requiresInput(HitObject obj) => obj is not Spinner { IsAutoCompleted: true };

        private List<DifficultyHitObject> createDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
        {
            List<DifficultyHitObject> objects = new List<DifficultyHitObject>(beatmap.HitObjects.Count);

            double clockRate = ModUtils.CalculateRateWithMods(mods);
            bool relax = mods.Any(m => m is OsuModRelax);

            // Wind Up and Wind Down change the rate over the beatmap. Time every object as it is played,
            // and give each the rate at its start. The ramp is incompatible with every other rate mod.
            var ramp = mods.OfType<ModTimeRamp>().FirstOrDefault();

            // Freeze Frame lengthens the preempt of every object by the time since its combo started. Keep that apart,
            // so the extra time on screen counts only towards reading and the approach rate stays the beatmap's.
            double[]? freezeFrameExtensions = mods.Any(m => m is OsuModFreezeFrame) ? OsuModFreezeFrame.PreemptExtensions(beatmap) : null;

            // Keep original indices for Freeze Frame and original timestamps for the gap across skipped spinners.
            var hits = beatmap.HitObjects;

            int nextIndex(int index)
            {
                index++;
                while (index < hits.Count && !requiresInput(hits[index]))
                    index++;

                return index;
            }

            int previous = nextIndex(-1);
            for (int i = nextIndex(previous); i < hits.Count;)
            {
                int following = nextIndex(i);
                var next = following < hits.Count ? (OsuHitObject)hits[following] : null;
                var current = ramp == null
                    ? new OsuDifficultyHitObject(hits[i], hits[previous], clockRate, objects, objects.Count, next)
                    : new OsuDifficultyHitObject(hits[i], hits[previous], ramp.ApplyToRate(hits[i].StartTime), ramp.ToPlayTime, objects, objects.Count, next);
                if (freezeFrameExtensions != null)
                    current.FreezeFrameExtension = freezeFrameExtensions[i];

                current.CalculateOverlapFlow();

                objects.Add(current);
                previous = i;
                i = following;
            }

            if (relax)
                OsuDifficultyHitObject.CalculateRelaxTiming(objects);

            if (TouchModel.AppliesTo(mods))
                TouchModel.Apply(objects.Cast<OsuDifficultyHitObject>().ToList());

            return objects;
        }

        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods)
        {
            var skills = new List<Skill>
            {
                CreateAimSkill(mods, true),
                CreateAimSkill(mods, false),
                new Speed(mods),
                new Reading(mods)
            };

            if (mods.Any(h => h is OsuModFlashlight))
                skills.Add(new Flashlight(mods, beatmap.HitObjects.Count(requiresInput)));

            return skills.ToArray();
        }

        private protected virtual Skill CreateAimSkill(Mod[] mods, bool includeSliders) => new Aim(mods, includeSliders);

        protected override Mod[] DifficultyAdjustmentMods => new Mod[]
        {
            new OsuModTouchDevice(),
            new OsuModDoubleTime(),
            new OsuModHalfTime(),
            new OsuModEasy(),
            new OsuModHardRock(),
            new OsuModFlashlight(),
            new OsuModHidden(),
        };
    }
}
